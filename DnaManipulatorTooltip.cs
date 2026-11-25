using System;
using UnityEngine;

namespace ProductionForecast;

/// <summary>
/// The vanilla DNA manipulator tooltip prints "Required work" as the very last
/// line, far below the "Progress speed" line it belongs with. This is a faithful
/// reimplementation of MachineDnaManipulator.CreateMachineTooltip that only moves
/// "Required work" directly under "Progress speed".
/// </summary>
internal static class DnaManipulatorTooltip
{
    internal static bool AllowModuleBonus;

    internal static void Render(RichTextBuilder builder, GameItem item)
    {
        bool working = MachineProgressHelper.GetMachineState(item).Equals(MachineProgressHelper.STATE_WORKING);
        MachineDnaManipulator.OperationPlan plan = working ? null : MachineDnaManipulator.PlanOperation(item);

        // "Required work" directly under the machine's "Progress speed" line.
        if (plan != null && plan.blockedReason.Length == 0)
        {
            builder.AddLine(
                LocHelper.GetLocalizedMechanic("mech_machine_required_work") + " " + plan.progress,
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightGreen);
        }

        // The generic machinery tooltip normally prints this after progress
        // speed; move it below Required work so the ordering is:
        // progress speed, required work, module bonuses.
        AllowModuleBonus = true;
        try
        {
            MachineryHelper.AddTooltipModuleBonus(builder, item);
        }
        finally
        {
            AllowModuleBonus = false;
        }

        builder.AddLine(" ");

        bool ejectOn = MachineDnaManipulator.IsEjectEnabled(item);
        builder.AddLine(
            ejectOn ? PlantGeneticsText.EjectOn() : PlantGeneticsText.EjectOff(),
            ignoreEmpty: true,
            ejectOn ? RenderHandler.ColorPalette.LightGreen : RenderHandler.ColorPalette.LightOrange);
        builder.AddLine(PlantGeneticsText.EjectHint(), ignoreEmpty: true, RenderHandler.ColorPalette.Gray);
        builder.AddLine(" ");

        if (working)
        {
            string operation = item.GetTagReadonly(MachineDnaManipulator.OPERATION_STRING).GetString();
            PlantTrait trait = PlantTraitRegistry.Get(item.GetTagReadonly(MachineDnaManipulator.OPERATION_TRAIT_STRING).GetString());
            string status = operation.Equals("apply") && trait != null
                ? PlantGeneticsText.StatusApplying(trait.displayName)
                : PlantGeneticsText.StatusExtracting();
            builder.AddLine(status, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);

            var (current, target) = MachineProgressHelper.GetProgress(item);
            builder.AddProgressBar((float)current / Mathf.Max(1, target), 10, RenderHandler.ColorPalette.LightGreen, RenderHandler.ColorPalette.VeryDarkGreen, null, " ");
            builder.AddLine(current + "/" + target, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);
            builder.AddLine(
                PlantGeneticsText.SuccessChance(item.GetTagReadonly(MachineDnaManipulator.OPERATION_SUCCESS_INT).GetInt()),
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightCyan);
            return;
        }

        if (plan == null)
        {
            builder.AddLine(PlantGeneticsText.StatusReady(), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
            return;
        }

        if (plan.blockedReason.Length > 0)
        {
            builder.AddLine(PlantGeneticsText.CannotStart(plan.blockedReason), ignoreEmpty: true, RenderHandler.ColorPalette.LightRed);
            return;
        }

        if (plan.operation.Equals("apply"))
        {
            builder.AddLine(
                plan.isStacking
                    ? PlantGeneticsText.NextApplyStack(plan.trait.displayName)
                    : PlantGeneticsText.NextApply(plan.trait.displayName),
                ignoreEmpty: true,
                RenderHandler.ColorPalette.LightGreen);
        }
        else
        {
            bool refill = PlantGeneticsHelper.GetDiskTrait(MachineDnaManipulator.GetOutputDiskSlot(item).childItem) != null;
            string next = plan.trait == null
                ? PlantGeneticsText.NextExtractRandom()
                : (refill
                    ? PlantGeneticsText.NextExtractRefill(plan.trait.displayName)
                    : PlantGeneticsText.NextExtractTrait(plan.trait.displayName));
            builder.AddLine(next, ignoreEmpty: true, RenderHandler.ColorPalette.LightGreen);

            bool kept = MachineDnaManipulator.HasStabilizer(item);
            builder.AddLine(
                kept ? PlantGeneticsText.TargetKept() : PlantGeneticsText.TargetDestroyed(),
                ignoreEmpty: true,
                kept ? RenderHandler.ColorPalette.LightGreen : RenderHandler.ColorPalette.LightOrange);
        }

        builder.AddLine(PlantGeneticsText.SuccessChance(plan.successChance), ignoreEmpty: true, RenderHandler.ColorPalette.LightCyan);
    }
}
