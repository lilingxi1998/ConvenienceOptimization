using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ConvenienceOptimization
{
    // 只在建筑缺少支撑时跳过报错和自动补地基。蓝图自带的地基、连接判定和错误提示均由原版处理。
    [HarmonyPatch(typeof(BuildTool_BlueprintPaste), nameof(BuildTool_BlueprintPaste.CheckBuildConditions))]
    internal static class IgnoreGroundBlueprintPatch
    {
        private const int ExpectedSites = 8;
        private const int ExpectedReforms = 6;

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var gates = new List<(int Start, Label Exit)>(ExpectedSites);
            MethodInfo enabled = typeof(IgnoreGroundCommon).GetProperty(nameof(IgnoreGroundCommon.IsEnabled),
                BindingFlags.Static | BindingFlags.NonPublic)?.GetGetMethod(true);

            // 先完整验证，再修改；其它补丁改变了任一目标块时保留传入的整条指令流。
            if (enabled == null || !FindGates(code, gates))
            {
                ConvenienceOptimizationPlugin.LogWarning(
                    $"无需地基建造：蓝图地基检查结构不匹配（已识别 {gates.Count}/{ExpectedSites}），本次不修改蓝图判定。");
                return code;
            }

            for (int i = gates.Count - 1; i >= 0; i--)
            {
                var gate = gates[i];
                code.InsertRange(gate.Start, new[]
                {
                    new CodeInstruction(OpCodes.Call, enabled),
                    new CodeInstruction(OpCodes.Brtrue, gate.Exit),
                });
            }
            return code;
        }

        private static bool FindGates(List<CodeInstruction> code, List<(int Start, Label Exit)> gates)
        {
            // 高编号局部变量指令后可能有填充 nop。只在匹配视图中略过，不改动原指令、标签或异常块。
            var offsets = new List<int>(code.Count);
            int reformCalls = 0;
            for (int i = 0; i < code.Count; i++)
            {
                if (code[i].opcode != OpCodes.Nop)
                {
                    offsets.Add(i);
                }
                if (CallsTool(code[i], "ComputeReform"))
                {
                    reformCalls++;
                }
            }

            int matchedReforms = 0;
            int doubleStores = 0;
            for (int i = 0; i < offsets.Count; i++)
            {
                CodeInstruction At(int index) => code[offsets[index]];
                if (!At(i).LoadsConstant((int)EBuildCondition.NeedGround) || i + 1 >= offsets.Count
                    || (!IsCondition(At(i + 1), OpCodes.Stfld) && At(i + 1).opcode != OpCodes.Dup))
                {
                    continue;
                }

                // 多层建筑有一处同时赋值给当前层和底层：dup; stloc; stfld; ldloc; stfld。
                bool paired = At(i + 1).opcode == OpCodes.Dup;
                int first = i - (paired ? 2 : 1);
                int message = i + (paired ? 6 : 2);
                if (first < 1 || message + 5 >= offsets.Count
                    || At(first - 1).opcode.FlowControl != FlowControl.Cond_Branch
                    || !LoadsPreview(At(first)) || !LoadsPreview(At(i - 1)))
                {
                    return false;
                }
                if (paired)
                {
                    if ((At(i + 2).opcode != OpCodes.Stloc && At(i + 2).opcode != OpCodes.Stloc_S)
                        || !IsCondition(At(i + 3), OpCodes.Stfld)
                        || (At(i + 4).opcode != OpCodes.Ldloc && At(i + 4).opcode != OpCodes.Ldloc_S)
                        || !Equals(At(i + 2).operand, At(i + 4).operand)
                        || !IsCondition(At(i + 5), OpCodes.Stfld))
                    {
                        return false;
                    }
                    doubleStores++;
                }

                // AddErrorMessage(preview.condition, preview) 后，六处还会 ComputeReform(preview)。
                bool SamePreview(int index) => LoadsPreview(At(index)) && Equals(At(index).operand, At(i - 1).operand);
                if (At(message).opcode != OpCodes.Ldarg_0 || !SamePreview(message + 1)
                    || !IsCondition(At(message + 2), OpCodes.Ldfld) || !SamePreview(message + 3)
                    || !CallsTool(At(message + 4), nameof(BuildTool_BlueprintPaste.AddErrorMessage)))
                {
                    return false;
                }
                int exit = message + 5;
                if (At(exit).opcode == OpCodes.Ldarg_0)
                {
                    if (paired || exit + 3 >= offsets.Count || !SamePreview(exit + 1)
                        || !CallsTool(At(exit + 2), "ComputeReform"))
                    {
                        return false;
                    }
                    matchedReforms++;
                    exit += 3;
                }

                // 复用每个分支自身的 break/continue 目标，不推断循环边界。拒绝有其它入口的代码块。
                if ((At(exit).opcode != OpCodes.Br && At(exit).opcode != OpCodes.Br_S)
                    || !(At(exit).operand is Label target))
                {
                    return false;
                }
                for (int j = offsets[first]; j <= offsets[exit]; j++)
                {
                    if (!InstructionSafety.IsStraightLine(code[j]))
                    {
                        return false;
                    }
                }
                gates.Add((offsets[first], target));
            }
            return gates.Count == ExpectedSites && doubleStores == 1
                && matchedReforms == ExpectedReforms && reformCalls == ExpectedReforms;
        }

        private static bool LoadsPreview(CodeInstruction instruction)
        {
            return (instruction.opcode == OpCodes.Ldloc || instruction.opcode == OpCodes.Ldloc_S)
                && instruction.operand is LocalVariableInfo local && local.LocalType == typeof(BuildPreview);
        }

        private static bool IsCondition(CodeInstruction instruction, OpCode opcode)
        {
            return instruction.opcode == opcode && instruction.operand is FieldInfo field
                && field.DeclaringType == typeof(BuildPreview) && field.Name == nameof(BuildPreview.condition);
        }

        private static bool CallsTool(CodeInstruction instruction, string name)
        {
            return instruction.opcode == OpCodes.Call && instruction.operand is MethodInfo method
                && method.DeclaringType == typeof(BuildTool_BlueprintPaste) && method.Name == name;
        }
    }
}
