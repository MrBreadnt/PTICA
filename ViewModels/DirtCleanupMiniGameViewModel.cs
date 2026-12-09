using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Rendering;

namespace PTICA.ViewModels;

// Класс DirtCleanupMiniGameViewModel: миниигра удаления грязи курсором.
public sealed class DirtCleanupMiniGameViewModel : MiniGameViewModel
{
    private const int GridW = 120;
    private const int GridH = 120;
    private const int SubCells = 2;


    private const float DirtR = 0.30f;
    private const float DirtG = 0.28f;
    private const float DirtB = 0.26f;
    private const float MaxAlpha = 0.65f;


    private const float WipeRate = 60f;
    private const float WipeRadiusFrac = 0.15f;




    private const float FloorTileMul = 1.9f;




    private const float FloorAspectOverride = 0f;

    private const float FinishThreshold = 0.05f;

    private float[,]? _dirt;
    private float _initialTotal;
    private float _remaining;
    private bool _initialized;
    private int _floorTexId;
    private float _floorAspect = 1f;
    private bool _wasWiping;

    // Функция PrepareCoreAsync: готовит сетку грязи в фоновом потоке.
    protected override async Task PrepareCoreAsync()
    {
        var data = await Task.Run(() =>
        {
            var seed = Random.Shared.Next();
            var dirt = Noise.GenerateDirtBlobs(GridW, GridH, seed);
            ApplyEllipseMask(dirt);
            float total = 0;
            for (int y = 0; y < GridH; y++)
                for (int x = 0; x < GridW; x++)
                    total += dirt[x, y];
            return (dirt, total);
        });

        _dirt = data.dirt;
        _initialTotal = data.total;
        _remaining = data.total;
        _initialized = true;
        AsyncState = MiniGameAsyncState.Playing;
    }

    // Функция ApplyEllipseMask: применяет эллиптическую маску грязи.
    private static void ApplyEllipseMask(float[,] dirt)
    {
        float cx = GridW * 0.5f, cy = GridH * 0.5f;
        float rx = GridW * 0.45f, ry = GridH * 0.45f;
        const float Inner = 0.70f;
        const float Outer = 1.15f;

        for (int y = 0; y < GridH; y++)
            for (int x = 0; x < GridW; x++)
            {
                float nx = (x - cx) / rx;
                float ny = (y - cy) / ry;
                float r = MathF.Sqrt(nx * nx + ny * ny);
                float t = Math.Clamp((Outer - r) / (Outer - Inner), 0f, 1f);
                float mask = t * t * (3f - 2f * t);
                dirt[x, y] *= mask;
            }
    }

    // Функция Update: обновляет состояние за кадр.
    public override void Update(float dt, InputState input, int width, int height)
    {
        if (!_initialized || AsyncState != MiniGameAsyncState.Playing) return;
        if (!input.MouseLeft)
        {
            _wasWiping = false;
            return;
        }

        if (!_wasWiping)
            Audio?.PlayEffect(AssetPaths.Audio.Wipe);
        _wasWiping = true;

        float mx = input.MouseX;
        float my = input.MouseY - OverlayOffsetY;

        float cellW = width / (float)GridW;
        float cellH = height / (float)GridH;
        float wipeRadius = MathF.Min(width, height) * WipeRadiusFrac;

        int gxMin = Math.Max(0, (int)((mx - wipeRadius) / cellW));
        int gxMax = Math.Min(GridW - 1, (int)((mx + wipeRadius) / cellW));
        int gyMin = Math.Max(0, (int)((my - wipeRadius) / cellH));
        int gyMax = Math.Min(GridH - 1, (int)((my + wipeRadius) / cellH));

        float rate = WipeRate * dt;

        for (int gy = gyMin; gy <= gyMax; gy++)
            for (int gx = gxMin; gx <= gxMax; gx++)
            {
                float px = gx * cellW + cellW * 0.5f;
                float py = gy * cellH + cellH * 0.5f;
                float dx = px - mx, dy = py - my;
                float d = MathF.Sqrt(dx * dx + dy * dy);
                if (d > wipeRadius) continue;

                float remove = 1f - d / wipeRadius;
                remove *= remove;
                float amount = remove * rate;

                float prev = _dirt![gx, gy];
                float cur = MathF.Max(0f, prev - amount);
                _remaining -= (prev - cur);
                _dirt[gx, gy] = cur;
            }

        if (_initialTotal > 0 && _remaining < _initialTotal * FinishThreshold)
            Finish(true);
    }

    // Функция Render: формирует вывод кадра.
    public override void Render(Renderer r, int width, int height, FontAtlas font)
    {

        if (_floorTexId == 0 && Assets != null)
        {
            var path = AssetPaths.Environment.Ground;
            _floorTexId = Assets.LoadTextureOrDefault(path, 100, 180, 90, repeat: true);

            float autoAspect = Assets.GetTextureAspect(path);
            if (autoAspect <= 0f) autoAspect = 1f;
            _floorAspect = FloorAspectOverride > 0f ? FloorAspectOverride : autoAspect;
        }

        if (_floorTexId > 0)
        {



            float tileU = MathF.Min(width, height) * FloorTileMul;
            float u1 = width / tileU;
            float v1 = height * _floorAspect / tileU;

            r.DrawQuad2D(0, OverlayOffsetY, width, height, _floorTexId,
                Vector4.One, 0, 0, u1, v1);
        }
        else
        {
            r.DrawRect2D(0, OverlayOffsetY, width, height,
                new Vector4(0.55f, 0.45f, 0.35f, 1f));
        }

        if (!_initialized)
        {
            return;
        }


        float cW = width / (float)GridW;
        float cH = height / (float)GridH;
        float subW = cW / SubCells;
        float subH = cH / SubCells;

        for (int gy = 0; gy < GridH; gy++)
            for (int gx = 0; gx < GridW; gx++)
            {
                float mc = MathF.Max(
                    MathF.Max(GetDirt(gx, gy), GetDirt(gx + 1, gy)),
                    MathF.Max(GetDirt(gx, gy + 1), GetDirt(gx + 1, gy + 1)));
                if (mc < 0.02f) continue;

                for (int sy = 0; sy < SubCells; sy++)
                    for (int sx = 0; sx < SubCells; sx++)
                    {
                        float fx = (sx + 0.5f) / SubCells;
                        float fy = (sy + 0.5f) / SubCells;
                        float v = SampleBilinear(gx + fx, gy + fy);
                        if (v <= 0.02f) continue;

                        var col = new Vector4(DirtR, DirtG, DirtB, v * MaxAlpha);

                        r.DrawRect2D(
                            gx * cW + sx * subW,
                            OverlayOffsetY + gy * cH + sy * subH,
                            subW + 0.5f, subH + 0.5f,
                            col);
                    }
            }

        var hint = "Помой пол с помощью курсора";
        const float hs = 2f;
        var hsz = r.MeasureText2D(hint, hs, font);
        r.DrawText2D(hint, width / 2f - hsz.X / 2f, OverlayOffsetY + 20, hs, font,
            new Vector4(0f, 0f, 0f, 1f));
    }

    // Функция SampleBilinear: вычисляет двулинейную выборку загрязнения.
    private float SampleBilinear(float x, float y)
    {
        int x0 = (int)MathF.Floor(x);
        int y0 = (int)MathF.Floor(y);
        int x1 = x0 + 1, y1 = y0 + 1;
        float fx = x - x0, fy = y - y0;

        float v00 = GetDirt(x0, y0);
        float v10 = GetDirt(x1, y0);
        float v01 = GetDirt(x0, y1);
        float v11 = GetDirt(x1, y1);

        float vx0 = v00 + fx * (v10 - v00);
        float vx1 = v01 + fx * (v11 - v01);
        return vx0 + fy * (vx1 - vx0);
    }

    // Функция GetDirt: читает значение загрязнения.
    private float GetDirt(int x, int y)
    {
        if (x < 0 || x >= GridW || y < 0 || y >= GridH) return 0f;
        return _dirt![x, y];
    }
}
