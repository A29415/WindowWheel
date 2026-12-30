using System.Drawing;

namespace WindowWheel
{
    // Shared by the wheel, its layered border, and the smaller settings preview.
    internal sealed class WheelTheme
    {
        internal readonly bool Dark;
        internal readonly Color Rim, Gap, Top, Bottom, HubTop, HubBottom, HubEdge;
        internal readonly Color Text, Muted, Accent, ActiveTop, ActiveBottom, Button, Badge;

        private WheelTheme(bool dark)
        {
            Dark = dark;
            Rim = Tone(0xFAFCFF, 0xA392EA);
            Gap = Tone(0xD4E2F8, 0x8F85CA);
            Top = Tone(0xFFFFFF, 0x292B45);
            Bottom = Tone(0xF5F9FF, 0x202139);
            HubTop = Tone(0xF6FAFF, 0x484977);
            HubBottom = Tone(0xE3EFFF, 0x343458);
            HubEdge = Tone(0xBCD3F5, 0xB6A9F6);
            Text = Tone(0x182A4B, 0xFAFAFF);
            Muted = Tone(0x445E85, 0xD8D6F7);
            Accent = Tone(0x1167DF, 0xC6B4FF);
            ActiveTop = Tone(0x2C84F4, 0x8757E8);
            ActiveBottom = Tone(0x104FC2, 0x5931B9);
            Button = Tone(0xD8E9FF, 0x59538B);
            Badge = Tone(0x217AFE, 0x9263F3);
        }

        private Color Tone(int light, int dark)
        {
            return Color.FromArgb(unchecked((int)0xFF000000) | (Dark ? dark : light));
        }

        private static readonly WheelTheme Windows = new WheelTheme(false);
        private static readonly WheelTheme Shortcuts = new WheelTheme(true);
        internal static WheelTheme For(bool shortcuts) { return shortcuts ? Shortcuts : Windows; }
    }
}
