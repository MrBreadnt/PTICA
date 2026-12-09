using OpenTK.Mathematics;
using PTICA.Data;
using PTICA.Rendering;
using PTICA.ViewModels;

namespace PTICA.Gameplay.Activities;

// Класс DirtActivity: активность с грязью на поверхности.
public sealed class DirtActivity : ActivityRuntime
{
    public override float GraceSeconds => 15f;
    public override float PenaltyPerSecond => 0.05f;

    private readonly struct Splat
    {
        public readonly float OffsetX, OffsetZ, Size, R, G, B, A;
        public readonly int TexIdx;

        // Функция Splat: выполняет значимую функцию компонента.
        public Splat(float ox, float oz, float size,
                     float r, float g, float b, float a, int texIdx)
        {
            OffsetX = ox; OffsetZ = oz; Size = size;
            R = r; G = g; B = b; A = a;
            TexIdx = texIdx;
        }
    }

    private readonly Splat[] _splats;
    private readonly float _shadowScale;

    // Функция DirtActivity: выполняет значимую функцию компонента.
    public DirtActivity(ActivitySpawnData p) : base(p)
    {
        int seed = (int)(p.X * 10000f) ^ (int)(p.Z * 10000f) ^ 0x5F3759DF;
        var rng = new Random(seed);

        var list = new System.Collections.Generic.List<Splat>(10);


        {
            float size = 1.15f + (float)rng.NextDouble() * 0.30f;
            float r0 = 0.08f + (float)rng.NextDouble() * 0.04f;
            list.Add(new Splat(
                0f, 0f, size,
                r0, r0 * 0.72f, r0 * 0.50f,
                0.85f,
                rng.Next(16)));
        }


        int medCount = 2 + rng.Next(2);
        for (int i = 0; i < medCount; i++)
        {
            float ang = (float)(rng.NextDouble() * Math.PI * 2);
            float dist = 0.35f + (float)rng.NextDouble() * 0.35f;
            float size = 0.45f + (float)rng.NextDouble() * 0.30f;
            float r0 = 0.09f + (float)rng.NextDouble() * 0.05f;
            list.Add(new Splat(
                MathF.Cos(ang) * dist,
                MathF.Sin(ang) * dist,
                size,
                r0, r0 * 0.72f, r0 * 0.50f,
                0.75f + (float)rng.NextDouble() * 0.15f,
                rng.Next(16)));
        }


        int speckCount = 3 + rng.Next(3);
        for (int i = 0; i < speckCount; i++)
        {
            float ang = (float)(rng.NextDouble() * Math.PI * 2);
            float dist = 0.65f + (float)rng.NextDouble() * 0.75f;
            float size = 0.12f + (float)rng.NextDouble() * 0.18f;
            float r0 = 0.11f + (float)rng.NextDouble() * 0.06f;
            list.Add(new Splat(
                MathF.Cos(ang) * dist,
                MathF.Sin(ang) * dist,
                size,
                r0, r0 * 0.72f, r0 * 0.50f,
                0.45f + (float)rng.NextDouble() * 0.30f,
                rng.Next(16)));
        }

        _splats = list.ToArray();
        _shadowScale = 1.10f + (float)rng.NextDouble() * 0.25f;
    }

    // Функция Render: формирует вывод кадра.
    public override void Render(Renderer r)
    {
        var textures = r.StainTextures;
        if (textures.Length == 0) return;

        float t = (float)DateTime.Now.TimeOfDay.TotalSeconds;
        float pulse = State == ActivityState.Penalizing
            ? 0.6f + 0.4f * MathF.Sin(t * 5f)
            : 0f;

        var cmds = new System.Collections.Generic.List<DrawCommand>(_splats.Length + 2);
        int mainTex = textures[_splats[0].TexIdx % textures.Length];


        cmds.Add(new DrawCommand
        {
            Type = DrawCommand.CmdGround,
            TexId = mainTex,
            X = Point.X,
            Y = 0.01f,
            Z = Point.Z,
            Size = _splats[0].Size * _shadowScale,
            Aspect = -1f,
            R = 0.08f,
            G = 0.06f,
            B = 0.05f,
            A = 0.25f,
        });


        if (State == ActivityState.Penalizing)
        {
            cmds.Add(new DrawCommand
            {
                Type = DrawCommand.CmdGround,
                TexId = mainTex,
                X = Point.X,
                Y = 0.015f,
                Z = Point.Z,
                Size = _splats[0].Size * (1.10f + 0.20f * pulse),
                Aspect = -1f,
                R = 0.90f,
                G = 0.10f,
                B = 0.05f,
                A = 0.30f * pulse,
            });
        }


        const float Y = 0.03f;
        foreach (var s in _splats)
        {
            int tex = textures[s.TexIdx % textures.Length];
            cmds.Add(new DrawCommand
            {
                Type = DrawCommand.CmdGround,
                TexId = tex,
                X = Point.X + s.OffsetX,
                Y = Y,
                Z = Point.Z + s.OffsetZ,
                Size = s.Size,
                Aspect = -1f,
                R = s.R,
                G = s.G,
                B = s.B,
                A = s.A,
            });
        }

        r.DrawBatch(cmds.ToArray(), cmds.Count);
    }

    // Функция CreateMiniGame: выполняет значимую функцию компонента.
    public override MiniGameViewModel CreateMiniGame() => new DirtCleanupMiniGameViewModel();
}
