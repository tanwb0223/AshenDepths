using Godot;

namespace AshenDepths;

/// <summary>
/// EPX / Scale2x 2x pixel-art upscaler. Legacy 1x art (tiles, actors, props, item atlas,
/// runtime hero/npc sprites) is upscaled once on load and drawn at half logical scale, so
/// each art pixel maps to fewer screen pixels and diagonals render smoothly at 720p.
/// </summary>
public static class PixelUpscale
{
    public static Image Scale2x(Image src)
    {
        int w = src.GetWidth(), h = src.GetHeight();
        if (w <= 0 || h <= 0) return src;
        byte[] s = src.GetData();
        int stride = w * 4;
        int dw = w * 2, dh = h * 2;
        var d = new byte[dw * dh * 4];
        int dstStride = dw * 4;

        uint At(int x, int y)
        {
            if (x < 0) x = 0; else if (x >= w) x = w - 1;
            if (y < 0) y = 0; else if (y >= h) y = h - 1;
            int o = y * stride + x * 4;
            return (uint)(s[o] | (s[o + 1] << 8) | (s[o + 2] << 16) | (s[o + 3] << 24));
        }

        void Write(int x, int y, uint c)
        {
            int o = y * dstStride + x * 4;
            d[o] = (byte)(c & 0xff);
            d[o + 1] = (byte)((c >> 8) & 0xff);
            d[o + 2] = (byte)((c >> 16) & 0xff);
            d[o + 3] = (byte)((c >> 24) & 0xff);
        }

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                uint p = At(x, y);
                uint u = At(x, y - 1), dn = At(x, y + 1), l = At(x - 1, y), r = At(x + 1, y);
                uint tl = p, tr = p, bl = p, br = p;
                if (u == l && u != dn && l != r) tl = u;
                if (u == r && u != dn && r != l) tr = u;
                if (dn == l && dn != u && l != r) bl = dn;
                if (dn == r && dn != u && r != l) br = dn;
                Write(x * 2, y * 2, tl);
                Write(x * 2 + 1, y * 2, tr);
                Write(x * 2, y * 2 + 1, bl);
                Write(x * 2 + 1, y * 2 + 1, br);
            }
        }
        return Image.CreateFromData(dw, dh, false, Image.Format.Rgba8, d);
    }

    public static ImageTexture Scale2xTexture(Image src) => ImageTexture.CreateFromImage(Scale2x(src));
}
