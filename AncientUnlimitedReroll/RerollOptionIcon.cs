using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Events;

namespace AncientUnlimitedReroll;

[HarmonyPatch(typeof(NEventOptionButton), "_Ready")]
internal static class RerollOptionIcon
{
    private static readonly Lazy<Texture2D?> Texture = new(CreateTexture);

    private static void Postfix(NEventOptionButton __instance)
    {
        if (__instance.Option.TextKey != AncientReroll.ChoiceKey || Texture.Value is not { } texture)
        {
            return;
        }

        var icon = __instance.GetNode<TextureRect>("%RelicIcon");
        icon.GetNode<TextureRect>("%Outline").Hide();
        icon.Texture = texture;
        icon.Modulate = __instance.Option.IsLocked ? new Color(0.65f, 0.65f, 0.65f) : Colors.White;
        icon.Show();
    }

    private static Texture2D? CreateTexture()
    {
        const string svg = """
            <svg xmlns="http://www.w3.org/2000/svg" width="64" height="64" viewBox="0 0 64 64">
              <g fill="none" stroke-linecap="round" stroke-linejoin="round">
                <path d="M12 27a21 21 0 0 1 36-9l5 6m0-12v12H41M52 37a21 21 0 0 1-36 9l-5-6m0 12V40h12"
                      stroke="#392715" stroke-width="10"/>
                <path d="M12 27a21 21 0 0 1 36-9l5 6m0-12v12H41M52 37a21 21 0 0 1-36 9l-5-6m0 12V40h12"
                      stroke="#f5d187" stroke-width="6"/>
              </g>
            </svg>
            """;
        using var image = new Image();
        return image.LoadSvgFromString(svg) == Error.Ok ? ImageTexture.CreateFromImage(image) : null;
    }
}
