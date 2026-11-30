using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;

namespace AncientUnlimitedReroll;

internal static class RerollSettingsUi
{
    private const string SectionName = "AncientRerollSettings";
    private const string SettingsFile = "settings";

    internal static RerollLimits Read() => RerollFiles.Read<RerollLimits>(SettingsFile) ?? RerollLimits.Unlimited;

    [HarmonyPatch(typeof(NSettingsScreen), "_Ready")]
    private static class SettingsPatch
    {
        private static void Postfix(NSettingsScreen __instance)
        {
            var panel = __instance.GetNode<NSettingsPanel>("%GeneralSettings");
            var section = new VBoxContainer { Name = SectionName };
            var text = ModLocalization.Current;
            var limits = Read();
            var perRun = AddLimit(section, "PerRun", text.PerRun, limits.PerRun);
            var perAncient = AddLimit(section, "PerAncient", text.PerAncient, limits.PerAncient);
            section.AddChild(new Label {
                Text = text.SettingsHint,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });

            void Save(double _) =>
                RerollFiles.Write(SettingsFile, new RerollLimits((int)perRun.Value, (int)perAncient.Value));

            perRun.ValueChanged += Save;
            perAncient.ValueChanged += Save;
            panel.Content.AddChild(section);
            panel.CallDeferred(NSettingsPanel.MethodName.RefreshSize);
        }
    }

    private static SpinBox AddLimit(VBoxContainer section, string name, string text, int value)
    {
        var row = new HBoxContainer();
        row.AddChild(new Label {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        });

        var input = new SpinBox {
            Name = name,
            MinValue = 0,
            MaxValue = int.MaxValue,
            Step = 1,
            Value = value,
            CustomMinimumSize = new Vector2(135, 0)
        };
        row.AddChild(input);
        section.AddChild(row);
        return input;
    }
}
