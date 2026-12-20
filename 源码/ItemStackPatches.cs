using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace ConvenienceOptimization
{
    // 把 StorageComponent 中所有按全局 itemStackCount 初始化新槽容量的方法，
    // 改为调用按仓储实例计算的 ItemStackMultiplierFeature.GetCapacity。
    [HarmonyPatch]
    internal static class ItemStackStoragePatches
    {
        private static readonly HashSet<string> TargetMethodNames = new HashSet<string>
        {
            nameof(StorageComponent.AddCargo),
            nameof(StorageComponent.AddItem),
            nameof(StorageComponent.AddItemStacked),
            nameof(StorageComponent.AddItemFiltered),
            nameof(StorageComponent.AddItemFilteredBanOnly),
            nameof(StorageComponent.AddItemForSort),
            nameof(StorageComponent.AddItemBanGridFirst),
            nameof(StorageComponent.SetFilter),
            nameof(StorageComponent.Sort),
        };

        [HarmonyTargetMethods]
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (MethodInfo method in typeof(StorageComponent).GetMethods(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (TargetMethodNames.Contains(method.Name))
                {
                    yield return method;
                }
            }
        }

        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return StackCountRewriter.Rewrite(instructions, original);
        }
    }

    // 配送器的插入量预计算直接读取 itemStackCount，这里让建筑仓储链改用原版单格容量。
    [HarmonyPatch(typeof(DispenserComponent), nameof(DispenserComponent.InsertIntoStoragePrecalc))]
    internal static class ItemStackDispenserPatch
    {
        [HarmonyTranspiler]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            return StackCountRewriter.Rewrite(instructions, original);
        }
    }

    // 将 itemStackCount[itemId] 替换为容量查询。仓储需要压入实例，配送器只需要物品 ID。
    // 每个方法独立校验，不能只替换数组加载或只替换配送器的部分读取。
    internal static class StackCountRewriter
    {
        private const int DispenserReads = 6;
        private static readonly FieldInfo StackCounts = typeof(StorageComponent).GetField(nameof(StorageComponent.itemStackCount));

        internal static IEnumerable<CodeInstruction> Rewrite(
            IEnumerable<CodeInstruction> instructions, MethodBase original)
        {
            var code = new List<CodeInstruction>(instructions);
            bool dispenser = original.DeclaringType == typeof(DispenserComponent);
            int expected = dispenser ? DispenserReads : 1;
            var reads = new List<(int Load, int Element)>(expected);
            string name = dispenser ? nameof(ItemStackMultiplierFeature.GetBuildingBaseSize)
                                    : nameof(ItemStackMultiplierFeature.GetCapacity);
            MethodInfo capacity = typeof(ItemStackMultiplierFeature).GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            if (StackCounts == null || !StackCounts.IsStatic || StackCounts.FieldType != typeof(int[])
                || capacity == null || original.IsStatic
                || !FindReads(code, original, reads) || reads.Count != expected)
            {
                ConvenienceOptimizationPlugin.LogWarning(
                    $"堆叠倍率：{original.DeclaringType?.Name}.{original} 指令不匹配（已确认 {reads.Count}/{expected} 处），保留该方法原有指令。");
                return code;
            }

            // 复制后替换，保留入口标签，不修改上游补丁传入的指令对象。
            foreach (var read in reads)
            {
                code[read.Load] = new CodeInstruction(code[read.Load])
                {
                    opcode = dispenser ? OpCodes.Nop : OpCodes.Ldarg_0,
                    operand = null,
                };
                code[read.Element] = new CodeInstruction(code[read.Element]) { opcode = OpCodes.Call, operand = capacity };
            }
            return code;
        }

        private static bool FindReads(List<CodeInstruction> code, MethodBase original, List<(int Load, int Element)> reads)
        {
            ParameterInfo[] parameters = original.GetParameters();
            for (int i = 0; i < code.Count; i++)
            {
                if (!Equals(code[i].operand, StackCounts))
                {
                    continue;
                }
                if (code[i].opcode != OpCodes.Ldsfld || code[i].blocks.Count != 0
                    || (i > 0 && code[i - 1].opcode.OpCodeType == OpCodeType.Prefix)
                    || !TryMatchIndex(code, i + 1, original.Name, parameters, out int end)
                    || end >= code.Count || code[end].opcode != OpCodes.Ldelem_I4)
                {
                    return false;
                }

                // 不允许其它分支跳入索引表达式或绕过数组加载直接取值。
                for (int j = i + 1; j <= end; j++)
                {
                    if (!InstructionSafety.IsStraightLine(code[j]))
                    {
                        return false;
                    }
                }
                reads.Add((i, end));
            }
            return true;
        }

        // 只接受当前原版的四种物品 ID 读取方式，不跨过未知指令搜索下一个 ldelem.i4。
        private static bool TryMatchIndex(List<CodeInstruction> code, int start, string methodName,
            ParameterInfo[] parameters, out int end)
        {
            end = start;
            switch (methodName)
            {
                case nameof(StorageComponent.AddCargo):
                    end += 2;
                    return end < code.Count && parameters.Length > 0 && parameters[0].ParameterType == typeof(Cargo).MakeByRefType()
                        && code[start].opcode == OpCodes.Ldarg_1
                        && LoadsItemField(code[start + 1], typeof(Cargo), nameof(Cargo.item), typeof(short));

                case nameof(StorageComponent.Sort):
                    end += 3;
                    var pair = typeof(KeyValuePair<int, IDCNTINC>);
                    return end < code.Count && (code[start].opcode == OpCodes.Ldloca_S || code[start].opcode == OpCodes.Ldloca)
                        && code[start].operand is LocalVariableInfo local && local.LocalType == pair
                        && code[start + 1].opcode == OpCodes.Call
                        && code[start + 1].operand is MethodInfo getter && getter.DeclaringType == pair
                        && getter.Name == "get_Value" && getter.ReturnType == typeof(IDCNTINC)
                        && LoadsItemField(code[start + 2], typeof(IDCNTINC), nameof(IDCNTINC.id), typeof(int));

                default:
                    end++;
                    bool filter = methodName == nameof(StorageComponent.SetFilter);
                    int index = filter ? 1 : 0;
                    return end < code.Count && parameters.Length > index && parameters[index].ParameterType == typeof(int)
                        && code[start].opcode == (filter ? OpCodes.Ldarg_2 : OpCodes.Ldarg_1);
            }
        }

        private static bool LoadsItemField(CodeInstruction instruction, System.Type owner, string name, System.Type type)
        {
            return instruction.opcode == OpCodes.Ldfld && instruction.operand is FieldInfo field
                && field.DeclaringType == owner && field.Name == name && field.FieldType == type && !field.IsStatic;
        }
    }

    // 读档时 StorageComponent.Import 会用 ItemProto.StackSize 覆盖建筑仓储格子容量；
    // 这里在导入后把建筑仓储改回原版容量（不改动物品数量，溢出不处理）。
    [HarmonyPatch(typeof(StorageComponent), nameof(StorageComponent.Import))]
    internal static class ItemStackStorageImportPatch
    {
        [HarmonyPostfix]
        private static void Postfix(StorageComponent __instance)
        {
            if (__instance != null && __instance.entityId > 0)
            {
                ItemStackMultiplierFeature.RefreshStorage(__instance, false);
            }
        }
    }

    // 玩家读档后再刷新主背包与机甲常规仓储的格子容量。
    [HarmonyPatch(typeof(Player), nameof(Player.Import))]
    internal static class ItemStackPlayerImportPatch
    {
        [HarmonyPostfix]
        private static void Postfix(Player __instance)
        {
            ItemStackMultiplierFeature.RefreshPlayerStorages(__instance, false);
        }
    }

    // 配送清单单独读档时也刷新一次，避免依赖 Player.Import 的调用顺序。
    [HarmonyPatch(typeof(DeliveryPackage), nameof(DeliveryPackage.Import))]
    internal static class ItemStackDeliveryImportPatch
    {
        [HarmonyPostfix]
        private static void Postfix(DeliveryPackage __instance)
        {
            ItemStackMultiplierFeature.RefreshDeliveryPackage(__instance);
        }
    }
}
