using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;

static class IconBuilder
{
    static void Main(string[] args)
    {
        int[] sizes = { 16, 20, 24, 32, 48, 64, 128, 256 };
        using (var output = new BinaryWriter(File.Create(args[0])))
        {
            output.Write((short)0);
            output.Write((short)1);
            output.Write((short)sizes.Length);
            var images = new System.Collections.Generic.List<byte[]>();
            int offset = 6 + 16 * sizes.Length;
            foreach (int n in sizes)
            {
                using (var bmp = new Bitmap(n,n))
                using (var stream = new MemoryStream())
                {
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        Artwork.Logo(g,0,0,n);
                    }
                    bmp.Save(stream,ImageFormat.Png);
                    images.Add(stream.ToArray());
                    output.Write((byte)n);
                    output.Write((byte)n);
                    output.Write((short)0);
                    output.Write((short)1);
                    output.Write((short)32);
                    output.Write((int)stream.Length);
                    output.Write(offset);
                    offset += (int)stream.Length;
                }
            }
            foreach (var image in images) output.Write(image);
        }
    }
}
