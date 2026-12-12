using System;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

// All distances in metres. No scene access on worker threads. Pixel (0,0) is south-west,
// matching TerrainData.GetHeights [z,x], Texture2D.SetPixels32 and the runtime projection.
internal sealed partial class ReliefPlate
{
    private readonly float[,] heights;
    private readonly int level, side;
    private readonly bool upper;
    private readonly float origin, span, water, px;
    private readonly Color32[] colors;
    private readonly Game.Maps.MapTrail[] trails;

    internal ReliefPlate(float[,] heights, int level, bool upper, int size, float span, Game.Maps.MapTrail[] trails = null)
    {
        this.heights = heights;
        this.trails = trails;
        this.level = level;
        this.upper = upper;
        this.span = span;
        side = size;
        origin = level == 3 ? 0 : span / 2;
        px = size / (span * Game.Maps.MapViewport.TextureSpan);
        water = level == 2 ? 46.4f : 7f;
        colors = new Color32[size * size];
    }

    // Terrain height and water distance give different information. Shorelines follow the
    // water threshold, rings follow its distance field even where the beach is almost flat.
    internal Color32[] Bake()
    {
        var elevation = new float[side * side];
        var shore = new float[elevation.Length];
        Parallel.For(0, side, z =>
        {
            for (int x = 0; x < side; ++x)
            {
                int i = z * side + x;
                float h = Sample(World(x), World(z));
                elevation[i] = h;
                shore[i] = h >= water ? 0f : side;
            }
        });
        if (level != 3) CoastDistance(shore);
        Parallel.For(0, side, z =>
        {
            for (int x = 0; x < side; ++x)
            {
                int i = z * side + x;
                float u = World(x), v = World(z);
                float edge = span * .5f - Max(Abs(u - origin), Abs(v - origin));
                float weather = Noise(u * .13f, v * .13f) + .45f * Noise(u * .83f, v * .83f);
                float grain = Hash(x, z) - .5f;
                float h = elevation[i];
                Color32 tint;
                if (level != 3 && h < water)
                    tint = Sea(shore[i] / px, u, v);
                else
                {
                    float west = elevation[z * side + Max(0, x - 3)];
                    float east = elevation[z * side + Min(side - 1, x + 3)];
                    float north = elevation[Min(side - 1, z + 3) * side + x];
                    float south = elevation[Max(0, z - 3) * side + x];
                    tint = Land(u, v, h, (east - west) * px / 6f, (north - south) * px / 6f, weather);
                }
                // No extrapolation of traversable ground beyond the authored terrain.
                float limit = level == 3 ? edge - 12 : edge;
                float cliff = limit + (weather - .7f) * 12f + 12 * (Noise(u * .05f, v * .05f) - .5f);
                float fade = level != 3 && h < water ? Smooth(-4f, 7f, edge + (weather - .7f) * 9f) : Smooth(-3f, 11f, cliff);
                var ink = Mix(Rgb(0x14323d), tint, fade);
                ink = Shade(ink, grain * 13 + 9 * (weather - .7f));
                colors[i] = Mix(Rgb(0x122d37), ink, Smooth(-span * .11f, 3f, edge));
            }
        });
        DrawFeatures();
        // One paper texture across the painted symbols and the relief underneath.
        Parallel.For(0, side, z =>
        {
            for (int x = 0; x < side; ++x)
            {
                float u = World(x), v = World(z);
                int i = z * side + x;
                float edge = span * .5f - Max(Abs(u - origin), Abs(v - origin));
                float fibre = (Hash(x, z) - .5f) * 9 + (Noise(u * .7f, v * 1.3f) - .5f) * 11;
                colors[i] = Shade(colors[i], fibre * Smooth(-25, 0, edge));
            }
        });
        return colors;
    }

    private float World(int p) => origin + (p + .5f - side / 2f) / px;

    private float Sample(float worldX, float worldZ)
    {
        int last = heights.GetLength(0) - 1;
        float x = (worldX - origin) / span + .5f;
        float z = (worldZ - origin) / span + .5f;
        x = Clamp01(x) * last;
        z = Clamp01(z) * last;
        int a = Min((int)x, last - 1), b = Min((int)z, last - 1);
        return Lerp(Lerp(heights[b, a], heights[b, a + 1], x - a),
                    Lerp(heights[b + 1, a], heights[b + 1, a + 1], x - a), z - b);
    }

    private void CoastDistance(float[] field)
    {
        // Two-pass chamfer transform. Diagonal and straight neighbours have different costs.
        void Sweep(int i, int dx, int dz)
        {
            if (field[i] == 0) return;
            float flat = Min(field[i + dx], field[i + dz]) + 1;
            float diagonal = Min(field[i + dz - dx], field[i + dz + dx]) + 1.414214f;
            field[i] = Min(field[i], Min(flat, diagonal));
        }
        for (int z = 1; z < side; ++z)
            for (int x = 1; x < side - 1; ++x) Sweep(z * side + x, -1, -side);
        for (int z = side - 2; z >= 0; --z)
            for (int x = side - 2; x > 0; --x) Sweep(z * side + x, 1, side);
    }

    private Color32 Sea(float d, float x, float z)
    {
        float swell = Noise(x * .043f, z * .051f) * .85f + Noise(x * .11f, z * .15f) * .35f;
        float depth = d * (.78f + swell * .35f);
        Color32 sea = Mix(Rgb(0x428b88), Rgb(0x215563), Smooth(0, 15, depth));
        sea = Mix(sea, Rgb(0x133542), Smooth(8, 42, depth));
        sea = Shade(sea, 12 * (swell - .65f));
        float surf = d + (Noise(x * .4f, z * .4f) - .5f) * .32f;
        float rings = Band(surf - 1.6f, .21f) + .65f * Band(surf - 3, .16f) + .37f * Band(surf - 5.2f, .14f);
        float ripple = Smooth(.66f, .9f, Noise(x * .28f, z * 1.65f));
        sea = Mix(sea, Rgb(0x91c7b8), ripple * .17f + rings * .48f);
        return Mix(sea, Rgb(0xf5e0aa), Band(d, .7f) * .96f);
    }

    private Color32 Land(float x, float z, float h, float dx, float dz, float weather)
    {
        float slope = Sqrt(dx * dx + dz * dz);
        float light = (.8f + .82f * dx - .62f * dz) / Sqrt(1 + slope * slope);
        float variation = weather - .7f + .85f * (Noise(x * .045f, z * .045f) - .5f);
        Color32 ground;
        if (level == 3)
        {
            // The seabed is dry navigation space. Cyan shallows and muted violet cliffs.
            ground = Mix(Rgb(0x438586), Rgb(0x9fbfa4), Smooth(-.25f, 6f, h + variation * 3));
            ground = Mix(ground, Rgb(0x4d777c), Smooth(6, 17, h));
            ground = Mix(ground, Rgb(0x686782), Smooth(17, 32, h));
            ground = Mix(ground, Rgb(0xb9ae91), Smooth(32, 47, h));
            ground = Mix(ground, Rgb(0x192c43), Smooth(.42f, 2.5f, slope) * .68f);
            float other = upper ? 1 - Smooth(12, 29, h) : Smooth(16, 32, h);
            ground = Mix(ground, Rgb(0x183243), .53f * other);
        }
        else
        {
            float relative = h - water;
            float high = level == 1 ? 24 : 67;
            ground = Mix(Rgb(0x759269), Rgb(0xc4ba7d), .62f + variation);
            ground = Mix(ground, Rgb(0x50755c), Smooth(3, 11, relative) * (.69f - variation * .6f));
            ground = Mix(ground, Rgb(0xd0b27c), Smooth(high * .52f, high, relative) * .8f);
            ground = Mix(ground, Rgb(0x817664), Smooth(.46f, 1.8f, slope) * .89f);
            ground = Mix(ground, Rgb(0xede5c5), Smooth(high + 3, high + 34, relative) * .8f);
            ground = Mix(Rgb(0xe6cf93), ground, Smooth(.18f, 2.3f, relative + variation * .66f));
            if (level == 2 && !upper) ground = Mix(ground, Rgb(0x233840), Smooth(18, 49, relative) * .52f);
        }
        // Relief light from NW, fine engraving across scarps, contours at fixed elevations.
        float interval = level == 2 ? 5 : 3;
        float contour = Abs(h / interval - Round(h / interval)) * interval;
        float line = Band(contour, Max(.012f, slope * .18f)) * Smooth(.08f, .45f, slope);
        float hatch = Sin((x - z * .53f + weather * .64f) * 8.5f) > .55f ? 1 : 0;
        float scalar = Clamp((light - .70f) * 67, -50f, 52f) + variation * 22;
        scalar -= line * 30 + hatch * 20 * Smooth(.55f, 1.6f, slope);
        if (level != 3 && h - water < .28f) scalar -= 30;
        return Mix(Shade(ground, scalar), Rgb(0x1c3240), Smooth(.85f, 2.3f, slope) * .29f);
    }

    private static float Hash(int x, int z)
    {
        uint n = unchecked((uint)x * 0x9E3779B1u + (uint)z * 0x85EBCA77u);
        n ^= n >> 16;
        n *= 0x7feb352d;
        n ^= n >> 15;
        return (n & 65535) / 65535f;
    }

    private static float Noise(float x, float z)
    {
        int a = FloorToInt(x), b = FloorToInt(z);
        float s = SmoothStep(0, 1, x - a), t = SmoothStep(0, 1, z - b);
        return Lerp(Lerp(Hash(a, b), Hash(a + 1, b), s), Lerp(Hash(a, b + 1), Hash(a + 1, b + 1), s), t);
    }

    private static float Smooth(float a, float b, float x) => SmoothStep(0, 1, (x - a) / (b - a));
    private static float Band(float x, float width) => 1 - Smooth(width * .35f, width * 1.4f, Abs(x));
    private static Color32 Rgb(int hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255);
    private static Color32 Mix(Color32 a, Color32 b, float blend) => Color32.Lerp(a, b, blend);
    private static Color32 Shade(Color32 c, float amount) =>
        new((byte)Clamp(c.r + amount, 0, 255), (byte)Clamp(c.g + amount, 0, 255), (byte)Clamp(c.b + amount, 0, 255), 255);

    partial void DrawFeatures();
}
