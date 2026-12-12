using UnityEngine;
using static UnityEngine.Mathf;

// Coordinates and stroke widths are world units. Resolution never changes a road's width.
internal sealed partial class ReliefPlate
{
    private int Pixel(float metres) => RoundToInt(side * .5f + (metres - origin) * px - .5f);

    private void Stroke(int ink, float width, float alpha, params float[] xy)
    {
        for (int i = 2; i < xy.Length; i += 2)
            Line(ink, width, alpha, xy[i - 2], xy[i - 1], xy[i], xy[i + 1]);
    }

    private void Dot(int ink, float size, float alpha, float x, float z) => Line(ink, size, alpha, x, z, x, z);

    // Analytic coverage of a round-capped segment, including subpixel lines.
    private void Line(int ink, float width, float alpha, float x, float z, float endX, float endZ)
    {
        var pigment = Rgb(ink);
        float dx = endX - x, dz = endZ - z;
        float inverse = 1f / Max(.00001f, dx * dx + dz * dz);
        float radius = width * .5f;
        int pad = CeilToInt(px * radius + 1);
        int left = Max(0, Pixel(Min(x, endX)) - pad), right = Min(side - 1, Pixel(Max(x, endX)) + pad);
        int bottom = Max(0, Pixel(Min(z, endZ)) - pad), top = Min(side - 1, Pixel(Max(z, endZ)) + pad);
        for (int row = bottom; row <= top; ++row)
        {
            float v = World(row) - z;
            for (int col = left; col <= right; ++col)
            {
                float u = World(col) - x;
                float t = Clamp01((u * dx + v * dz) * inverse);
                float a = u - dx * t, b = v - dz * t;
                float coverage = Clamp01((radius - Sqrt(a * a + b * b)) * px + .5f);
                if (coverage <= 0) continue;
                int i = row * side + col;
                colors[i] = Mix(colors[i], pigment, coverage * alpha);
            }
        }
    }

    // Soften surveyed corners without rounding off a hairpin on the cliff.
    private static float[] RoundCorners(float[] xy)
    {
        var smooth = new float[2 * xy.Length];
        smooth[0] = xy[0];
        smooth[1] = xy[1];
        for (int i = 2; i < xy.Length; i += 2)
        {
            float dx = xy[i] - xy[i - 2], dz = xy[i + 1] - xy[i - 1];
            float k = Min(.25f, 3.5f / Max(1, Sqrt(dx * dx + dz * dz)));
            smooth[i * 2 - 2] = xy[i - 2] + dx * k;
            smooth[i * 2 - 1] = xy[i - 1] + dz * k;
            smooth[i * 2] = xy[i] - dx * k;
            smooth[i * 2 + 1] = xy[i + 1] - dz * k;
        }
        smooth[^2] = xy[^2];
        smooth[^1] = xy[^1];
        return smooth;
    }

    // Distances to the surveyed centreline keep the passage readable at bends.
    // The rim varies with the local rock grain. At an open mouth it blends back
    // into the surrounding sea or seabed, instead of ending in a closed circle.
    private void Cutaway(bool waterway, params float[] path)
    {
        int left = side, right = 0, bottom = side, top = 0;
        var distance = new float[side * side];
        System.Array.Fill(distance, float.PositiveInfinity);
        for (int k = 2; k < path.Length; k += 2)
        {
            float x = path[k - 2], z = path[k - 1], dx = path[k] - x, dz = path[k + 1] - z;
            float inverse = 1 / Max(.00001f, dx * dx + dz * dz);
            int x0 = Max(0, Pixel(Min(x, x + dx) - 16)), x1 = Min(side - 1, Pixel(Max(x, x + dx) + 16));
            int z0 = Max(0, Pixel(Min(z, z + dz) - 16)), z1 = Min(side - 1, Pixel(Max(z, z + dz) + 16));
            left = Min(left, x0);
            right = Max(right, x1);
            bottom = Min(bottom, z0);
            top = Max(top, z1);
            for (int row = z0; row <= z1; row++)
                for (int col = x0; col <= x1; col++)
                {
                    float u = World(col) - x, v = World(row) - z;
                    float t = Clamp01((dx * u + dz * v) * inverse);
                    u -= dx * t;
                    v -= dz * t;
                    int i = row * side + col;
                    distance[i] = Min(distance[i], u * u + v * v);
                }
        }
        for (int row = bottom; row <= top; row++)
            for (int col = left; col <= right; col++)
            {
                int i = row * side + col;
                if (distance[i] > 16 * 16) continue;
                float x = World(col), z = World(row);
                float rock = Noise(x * .33f, z * .33f) + .45f * Noise(x, z) - .72f;
                float width = (waterway ? 8 : 6) + 3 * rock + (Noise(x * .09f, z * .09f) - .5f) * 4;
                float d = width - Sqrt(distance[i]);
                float mouth = waterway ? Smooth(120, 133, z) : Smooth(34, 45, z);
                float opacity = mouth * Smooth(-4.8f, -2.5f, d);
                var wall = Mix(Rgb(0x152c3a), Rgb(0x42646a), rock + .34f);
                var floor = waterway ? Sea(d, x, z) : Shade(Rgb(0x548482), rock * 37 + 2 * d);
                var ink = Mix(wall, floor, Smooth(-.7f, .3f, d));
                ink = Mix(ink, Rgb(waterway ? 0xc9b889 : 0x9ebdae), .83f * Band(d, .52f));
                colors[i] = Mix(colors[i], ink, opacity);
            }
    }

    private void Road(params float[] xy)
    {
        var curve = RoundCorners(RoundCorners(xy));
        Stroke(0x614326, 2.7f, .57f, curve);
        Stroke(0xe6c582, 1.88f, .93f, curve);
        Stroke(0xffedba, .66f, .8f, curve);
    }

    private void Bridge(float x, float z, float endX, float endZ, float width, bool stone = false)
    {
        var axis = new Vector2(endX - x, endZ - z);
        var half = Vector2.Perpendicular(axis.normalized) * (width * .5f - .25f);
        Line(0x142632, width + 1.3f, .86f, x, z, endX, endZ);
        Line(stone ? 0xcac6a6 : 0xcda56a, width, 1, x, z, endX, endZ);
        int steps = CeilToInt(axis.magnitude / (stone ? 1.55f : 1));
        for (int i = 0; i <= steps; ++i)
        {
            Vector2 p = new Vector2(x, z) + axis * (i / (float)steps);
            Line(0x43382e, .28f, .75f, p.x - half.x, p.y - half.y, p.x + half.x, p.y + half.y);
        }
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var h = sign * half;
            Line(0xffe0a3, .42f, 1, x + h.x, z + h.y, endX + h.x, endZ + h.y);
        }
    }

    private void Grove(int seed, float x, float z, float radius, int count)
    {
        var rng = new System.Random(seed);
        float Next() => (float)rng.NextDouble();
        for (int i = 0; i < count; ++i)
        {
            float a = Next() * 2 * PI, r = Sqrt(Next()) * radius;
            float u = x + r * Cos(a), v = z + r * Sin(a);
            if (Sample(u, v) < water + 1) continue;
            float d = 2.4f + Next() * 2.7f;
            Dot(0x203e36, d + .8f, .68f, u + .46f, v - .7f);
            Dot(0x344f39, d, .93f, u, v);
            Dot(Next() < .6f ? 0x58734a : 0x688655, d * .84f, 1, u - .08f * d, v + .11f * d);
            Dot(0xb6b473, .38f * d, .66f, u - d * .18f, v + d * .28f);
        }
    }

    private void Houses(params float[] xz)
    {
        for (int i = 0; i < xz.Length; i += 2)
        {
            float x = xz[i], z = xz[i + 1];
            float a = Hash((int)x, (int)z) * 2.1f;
            float cx = Cos(a) * 2.4f, cz = Sin(a) * 2.4f;
            Line(0x26322b, 6.2f, .7f, x - cx + 1, z - cz - 1, x + cx + 1, z + cz - 1);
            for (int k = -3; k <= 3; ++k)
            {
                float u = x - k * cz * .33f, v = z + k * cx * .33f;
                int tone = k == 0 ? 0xffdca3 : k > 0 ? 0xc6804c : 0x93462e;
                Line(0x422e23, 1.36f, 1, u - cx, v - cz, u + cx, v + cz);
                if (Abs(k) < 3) Line(tone, 1.1f, 1, u - cx * .93f, v - cz * .93f, u + cx * .93f, v + cz * .93f);
            }
        }
    }

    private void Platform(float x, float z, float size)
    {
        Dot(0x102635, size + 2, .9f, x + 1, z - 1);
        Dot(0x24353d, size, 1, x, z);
        Dot(0xdac594, size - 1.1f, 1, x, z);
        Dot(0x586567, size - 2.6f, 1, x, z);
        Dot(0xb5ac88, size - 4, 1, x, z);
        Dot(0x436069, size * .54f, 1, x, z);
        Dot(0xcbbd91, size * .54f - 1.1f, 1, x, z);
        if (size > 20)
        {
            for (int i = 0; i < 24; i++)
            {
                float a = i * PI / 12;
                float dx = Cos(a) * size, dz = Sin(a) * size;
                float k = i % 3 == 0 ? .08f : .275f;
                Line(0x36474a, .36f, .74f, x + dx * k, z + dz * k, x + dx * .45f, z + dz * .45f);
            }
            Dot(0x264451, size * .33f, .8f, x, z);
            Dot(0xe7d39b, size * .27f, .9f, x, z);
            Dot(0x486966, size * .21f, .95f, x, z);
        }
        for (int step = 0; step < 12; step++)
        {
            float angle = step * PI / 6;
            float u = x + Cos(angle) * (size * .5f - 1.7f);
            float v = z + Sin(angle) * (size * .5f - 1.7f);
            Dot(0x1d3942, 2.7f, .9f, u, v);
            Dot(0xe7d6a3, 1.65f, 1, u, v);
        }
    }

    private void Pillar(float x, float z)
    {
        Dot(0x101f32, 23, .6f, x + 1.2f, z - 1.2f);
        Dot(0x9fafa2, 22, 1, x, z);
        Dot(0x1a3a46, 20.3f, 1, x, z);
        Dot(0x456470, 17, 1, x, z);
        Dot(0x173846, 14.7f, 1, x, z);
        for (int k = 0; k < 12; k++)
        {
            float a = k * PI / 6;
            Dot(0x668384, 1.7f, .9f, x + Cos(a) * 8, z + Sin(a) * 8);
        }
    }

    private void Wreck(float x, float z, float length, float angle)
    {
        float c = Cos(angle), s = Sin(angle);
        void Hull(int ink, float width)
        {
            for (int k = -40; k <= 40; ++k)
            {
                float a = k * .025f, b = (1.05f - a * a) * width;
                float u = x + c * a * length * .5f, v = z + s * a * length * .5f;
                Line(ink, length * .019f, 1, u - s * b, v + c * b, u + s * b, v - c * b);
            }
        }
        Hull(0x1e3033, .21f * length);
        Hull(0xae7951, .16f * length);
        Hull(0x624c38, .12f * length);
        Line(0xddb170, 1, 1, x - c * length * .55f, z - s * length * .55f, x + c * length * .43f, z + s * length * .43f);
        Line(0xe5c694, 1.25f, 1, x - s * length * .25f, z + c * length * .25f, x + s * length * .25f, z - c * length * .25f);
    }
}
