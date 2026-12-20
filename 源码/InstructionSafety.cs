using System.Collections;
using System.Reflection;
using HarmonyLib;

namespace ConvenienceOptimization
{
    internal static class InstructionSafety
    {
        // 游戏的 HarmonyX 使用旧版 mscorlib 的 Label；跨框架只读取集合大小。
        private static readonly FieldInfo Labels = typeof(CodeInstruction).GetField("labels");

        // 不能确认没有跳入点和异常边界时，调用方应放弃整组改写。
        internal static bool IsStraightLine(CodeInstruction instruction)
        {
            return Labels?.GetValue(instruction) is ICollection labels
                && labels.Count == 0 && instruction.blocks.Count == 0;
        }
    }
}
