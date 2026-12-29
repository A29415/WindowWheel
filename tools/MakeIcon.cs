using System.Drawing;
using WindowWheel;
using System.Drawing.Imaging;
using System.IO;

internal class MakeIcon
{
    static byte[] Draw(int size)
    {
        using (var bitmap = new Bitmap(size, size))
        using (var g = Graphics.FromImage(bitmap))
        using (var data = new MemoryStream())
        {
            WheelLogo.Draw(g,new Rectangle(0,0,size,size));
            bitmap.Save(data,ImageFormat.Png);
            return data.ToArray();
        }
    }

    static void Main()
    {
        int[] sizes = {16,20,24,32,40,48,64,128,256};
        using (var f = new BinaryWriter(File.Create(@"build\Wheel.ico")))
        {
            f.Write((short)0); f.Write((short)1); f.Write((short)sizes.Length);
            int offset = 6 + 16*sizes.Length;
            var icons = new byte[sizes.Length][];
            for (int i=0; i<sizes.Length; i++)
            {
                icons[i] = Draw(sizes[i]);
                f.Write((byte)sizes[i]); f.Write((byte)sizes[i]); f.Write((short)0);
                f.Write((short)1); f.Write((short)32);
                f.Write(icons[i].Length); f.Write(offset);
                offset += icons[i].Length;
            }
            foreach (byte[] icon in icons) f.Write(icon);
        }
    }
}
