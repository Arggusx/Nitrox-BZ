using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Player_OnKill_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.OnKill(default(DamageType)));

#if BELOWZERO
    // Below Zero: GameModeManager.GetOption<bool>(GameOption.PermanentDeath)
    private static readonly MethodInfo SKIP_METHOD = Reflect.Method(() => GameModeManager.GetOption<bool>(default));
#else
    private static readonly MethodInfo SKIP_METHOD = Reflect.Method(() => GameModeUtils.IsPermadeath());
#endif

    public static IEnumerable<CodeInstruction> Transpiler(MethodBase original, IEnumerable<CodeInstruction> instructions)
    {
        List<CodeInstruction> instructionList = instructions.ToList();

        /**
        * Skips
        * if (GameModeUtils.IsPermadeath())
        * {
        *      SaveLoadManager.main.ClearSlotAsync(SaveLoadManager.main.GetCurrentSlot());
        *      this.EndGame();
        *      return;
        * }
        */
        for (int i = 0; i < instructionList.Count; i++)
        {
            CodeInstruction instr = instructionList[i];
            if (instr.opcode != OpCodes.Call || !instr.operand.Equals(SKIP_METHOD))
            {
                continue;
            }
#if BELOWZERO
            // Only the permanent death option, and drop its argument so that the stack stays balanced
            if (i == 0 || !instructionList[i - 1].LoadsConstant((long)GameOption.PermanentDeath))
            {
                continue;
            }
            instructionList[i - 1].opcode = OpCodes.Nop;
            instructionList[i - 1].operand = null;
#endif
            instr.opcode = OpCodes.Ldc_I4_0;
            instr.operand = null;
        }
        return instructionList;
    }
}
