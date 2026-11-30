using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes.Screens.ModdingScreen;

namespace AncientUnlimitedReroll;

internal static class RerollSettingsUi
{
    private const string ButtonName = "AncientRerollSettingsButton";
    private const string DialogName = "AncientRerollSettings";
    private const string SettingsFile = "settings";
    private const float ButtonSpace = 70;

    internal static RerollLimits Read() => RerollFiles.Read<RerollLimits>(SettingsFile) ?? RerollLimits.Unlimited;

    [HarmonyPatch(typeof(NModInfoContainer), nameof(NModInfoContainer.Fill))]
    private static class ShowSettingsPatch
    {
        private static void Postfix(NModInfoContainer __instance, Mod mod)
        {
            if (mod.manifest?.id != AncientReroll.ModId || mod.state != ModLoadState.Loaded)
            {
                HideButton(__instance);
                return;
            }

            var button = __instance.GetNodeOrNull<Button>(ButtonName);
            if (button == null)
            {
                button = new Button { Name = ButtonName, Visible = false };
                __instance.AddChild(button);
                button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
                button.OffsetLeft = 25;
                button.OffsetRight = -30;
                button.OffsetTop = -ButtonSpace;
                button.OffsetBottom = -16;
                button.AddThemeFontSizeOverride("font_size", 22);
                button.Pressed += () => ShowDialog(__instance);
            }

            button.Text = ModLocalization.Current.SettingsTitle;
            if (!button.Visible)
            {
                __instance.GetNode<Control>("ModDescription").OffsetBottom -= ButtonSpace;
                button.Show();
            }
        }
    }

    [HarmonyPatch(typeof(NModInfoContainer), nameof(NModInfoContainer.Clear))]
    private static class ClearSettingsPatch
    {
        private static void Postfix(NModInfoContainer __instance) => HideButton(__instance);
    }

    private static void HideButton(NModInfoContainer info)
    {
        if (info.GetNodeOrNull<Button>(ButtonName) is { Visible: true } button)
        {
            button.Hide();
            info.GetNode<Control>("ModDescription").OffsetBottom += ButtonSpace;
        }
    }

    private static void ShowDialog(NModInfoContainer info)
    {
        var text = ModLocalization.Current;
        var limits = Read();
        var dialog = info.GetNodeOrNull<AcceptDialog>(DialogName);
        if (dialog == null)
        {
            dialog = new AcceptDialog {
                Name = DialogName, Transient = true, Exclusive = true, DialogHideOnOk = false
            };
            var section = new VBoxContainer { Name = "Limits", CustomMinimumSize = new Vector2(500, 0) };
            section.AddThemeConstantOverride("separation", 12);
            var perRun = AddLimit(section, "PerRun", text.PerRun);
            var perAncient = AddLimit(section, "PerAncient", text.PerAncient);
            section.AddChild(new Label {
                Text = text.SettingsHint,
                AutowrapMode = TextServer.AutowrapMode.WordSmart
            });
            dialog.AddChild(section);
            info.AddChild(dialog);

            dialog.Confirmed += () =>
            {
                // Commit typed numbers before hiding the dialog and saving the values.
                perRun.Apply();
                perAncient.Apply();
                RerollFiles.Write(SettingsFile, new RerollLimits((int)perRun.Value, (int)perAncient.Value));
                dialog.Hide();
            };
        }

        dialog.Title = text.SettingsTitle;
        dialog.OkButtonText = text.SaveSettings;
        dialog.GetNode<SpinBox>("Limits/PerRunRow/PerRun").Value = limits.PerRun;
        dialog.GetNode<SpinBox>("Limits/PerAncientRow/PerAncient").Value = limits.PerAncient;
        dialog.PopupCentered();
    }

    private static SpinBox AddLimit(VBoxContainer section, string name, string text)
    {
        var row = new HBoxContainer { Name = name + "Row" };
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
            CustomMinimumSize = new Vector2(135, 0)
        };
        row.AddChild(input);
        section.AddChild(row);
        return input;
    }
}
