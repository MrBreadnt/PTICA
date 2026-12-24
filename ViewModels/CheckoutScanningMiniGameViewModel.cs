using System.Windows.Input;
using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Rendering;

namespace PTICA.ViewModels;

public sealed class CheckoutScanningMiniGameViewModel : MiniGameViewModel
{
    private const float RotationSpeed = 2.8f;
    private const float AngleTolerance = 12f * MathF.PI / 180f;
    private const float BeamLength = 100f;
    private const float BeamWidth = 10f;
    private const float BeamOffset = 68f;
    private const string ScannerImagePath = AssetPaths.Props.Scanner;

    private enum ProductSizeAxis
    {
        Width,
        Height,
    }

    private sealed record ProductDefinition(
        string TexturePath, ProductSizeAxis SizeAxis, float Size);

    private sealed record ProductSprite(
        int TextureId, float Aspect, ProductDefinition Definition);

    private static readonly ProductDefinition[] ProductCatalog =
    {
        new(AssetPaths.SpritesRoot + "/Props/product_1.png", ProductSizeAxis.Height, 300f),
        new(AssetPaths.SpritesRoot + "/Props/product_2.png", ProductSizeAxis.Height, 220f),
        new(AssetPaths.SpritesRoot + "/Props/product_3.png", ProductSizeAxis.Height, 340f),
    };

    private sealed class Product
    {
        public required int TextureId { get; init; }
        public required float X { get; init; }
        public required float Y { get; init; }
        public required float Width { get; init; }
        public required float Height { get; init; }
        public required float Rotation { get; init; }
    }

    private readonly int _totalCustomers;
    private readonly List<ProductSprite> _productSprites = new();
    private readonly List<Product> _products = new();
    private int _scannerTexture;
    private int _floorTexture;
    private int _currentCustomer;
    private float _scannerAngle;
    private bool _orderInitialized;
    private float _mouseX;
    private float _mouseY;

    public CheckoutScanningMiniGameViewModel(int customerCount)
    {
        _totalCustomers = Math.Clamp(customerCount, 1, 3);
    }

    protected override Task PrepareCoreAsync()
    {
        if (Assets == null)
            throw new InvalidOperationException("Checkout minigame requires an asset manager.");

        _scannerTexture = Assets.LoadTextureOrDefault(ScannerImagePath, 80, 110, 150);
        _floorTexture = Assets.LoadTextureOrDefault(
            AssetPaths.SpritesRoot + "/Environment/table.png", 130, 130, 130);
        foreach (var definition in ProductCatalog)
        {
            if (!float.IsFinite(definition.Size) || definition.Size <= 0f)
                throw new InvalidOperationException(
                    $"Product size must be a positive number: '{definition.TexturePath}'.");

            var textureId = Assets.LoadTexture(definition.TexturePath);
            _productSprites.Add(new ProductSprite(
                textureId, Assets.GetTextureAspect(definition.TexturePath), definition));
        }

        _currentCustomer = 1;
        return Task.CompletedTask;
    }

    public override void Update(float dt, InputState input, int width, int height)
    {
        _mouseX = input.MouseX;
        _mouseY = input.MouseY - OverlayOffsetY;
        if (AsyncState != MiniGameAsyncState.Playing)
            return;

        if (!_orderInitialized)
        {
            CreateOrder(width, height);
            _orderInitialized = true;
            return;
        }

        if (input.IsDown(Key.Q))
            _scannerAngle -= RotationSpeed * dt;
        if (input.IsDown(Key.E))
            _scannerAngle += RotationSpeed * dt;

        if (!input.MouseLeftPressed)
            return;

        var beamCenter = GetRotatedPoint(BeamOffset, 0f);
        var beam = new OrientedRect(beamCenter.X, beamCenter.Y, BeamLength, BeamWidth, _scannerAngle);

        for (int i = _products.Count - 1; i >= 0; i--)
        {
            var product = _products[i];
            if (MathF.Abs(NormalizeAngle(product.Rotation - _scannerAngle)) > AngleTolerance)
                continue;

            var item = new OrientedRect(
                product.X, product.Y, product.Width, product.Height, product.Rotation);
            if (!Intersects(beam, item))
                continue;

            _products.RemoveAt(i);
            Audio?.PlayEffect(AssetPaths.Audio.Success);
            if (_products.Count == 0)
            {
                if (_currentCustomer >= _totalCustomers)
                    Finish(true);
                else
                {
                    _currentCustomer++;
                    CreateOrder(width, height);
                }
            }
            return;
        }
    }

    public override void Render(Renderer r, int width, int height, FontAtlas font)
    {
        if (_floorTexture > 0)
            r.DrawQuad2D(0, 0, width, height, _floorTexture, Vector4.One, 0f, 0f, 1f, 1f);
        else
            r.DrawRect2D(0, 0, width, height, new Vector4(0.7f, 0.65f, 0.52f, 1f));

        const string instruction = "Луч на товар · Q/E — вращать · ЛКМ — сканировать";
        const float maxInstructionScale = 2f;
        var instructionSize = r.MeasureText2D(instruction, maxInstructionScale, font);
        float instructionScale = MathF.Min(maxInstructionScale, (width - 32f) / instructionSize.X);
        DrawCenteredText(r, instruction, width / 2f, 20f, instructionScale, font,
            new Vector4(0.08f, 0.08f, 0.08f, 1f));

        foreach (var product in _products)
        {
            r.DrawRotatedQuad2D(product.X, product.Y, product.Width, product.Height,
                product.TextureId, Vector4.One, product.Rotation);
        }

        var beamCenter = GetRotatedPoint(BeamOffset, 0f);
        r.DrawRotatedQuad2D(beamCenter.X, beamCenter.Y, BeamLength, BeamWidth, 0,
            new Vector4(1f, 0.05f, 0.05f, 0.95f), _scannerAngle);
        var scannerCenter = GetRotatedPoint(-70f, 30f);
        r.DrawRotatedQuad2D(scannerCenter.X, scannerCenter.Y, 300f, 200f, _scannerTexture,
            new Vector4(1f, 1f, 1f, 0.95f), _scannerAngle);
    }

    private Vector2 GetRotatedPoint(float offsetX, float offsetY)
    {
        float cos = MathF.Cos(_scannerAngle);
        float sin = MathF.Sin(_scannerAngle);
        return new Vector2(
            _mouseX + offsetX * cos - offsetY * sin,
            _mouseY + offsetX * sin + offsetY * cos);
    }

    private void CreateOrder(int width, int height)
    {
        _products.Clear();
        int count = Random.Shared.Next(2, 5);

        for (int i = 0; i < count; i++)
        {
            var sprite = _productSprites[Random.Shared.Next(_productSprites.Count)];
            float itemWidth = sprite.Definition.SizeAxis == ProductSizeAxis.Width
                ? sprite.Definition.Size
                : sprite.Definition.Size * sprite.Aspect;
            float itemHeight = sprite.Definition.SizeAxis == ProductSizeAxis.Height
                ? sprite.Definition.Size
                : sprite.Definition.Size / sprite.Aspect;
            float rotation = (Random.Shared.NextSingle() * 360f - 180f) * MathF.PI / 180f;
            float extentX = MathF.Abs(MathF.Cos(rotation)) * itemWidth * 0.5f +
                            MathF.Abs(MathF.Sin(rotation)) * itemHeight * 0.5f;
            float extentY = MathF.Abs(MathF.Sin(rotation)) * itemWidth * 0.5f +
                            MathF.Abs(MathF.Cos(rotation)) * itemHeight * 0.5f;
            float x = 0f, y = 0f;
            bool placed = false;
            for (int attempt = 0; attempt < 100; attempt++)
            {
                float minX = MathF.Min(width * 0.5f, extentX + 8f);
                float maxX = MathF.Max(minX + 1f, width - extentX - 8f);
                float minY = MathF.Min(height * 0.5f, 100f + extentY);
                float maxY = MathF.Max(minY + 1f, height - extentY - 40f);
                x = RandomCentered(minX, maxX);
                y = RandomCentered(minY, maxY);
                float radius = MathF.Sqrt(itemWidth * itemWidth + itemHeight * itemHeight) * 0.5f;
                if (_products.All(product =>
                    {
                        float otherRadius = MathF.Sqrt(
                            product.Width * product.Width + product.Height * product.Height) * 0.5f;
                        float minimumDistance = (radius + otherRadius) * 1.1f;
                        return DistanceSquared(x, y, product.X, product.Y) >=
                               minimumDistance * minimumDistance;
                    }))
                {
                    placed = true;
                    break;
                }
            }

            if (!placed)
            {
                x = RandomCentered(width * 0.35f, width * 0.65f);
                y = RandomCentered(height * 0.35f, height * 0.65f);
            }

            _products.Add(new Product
            {
                TextureId = sprite.TextureId,
                X = x,
                Y = y,
                Width = itemWidth,
                Height = itemHeight,
                Rotation = rotation,
            });
        }
    }

    private static void DrawCenteredText(
        Renderer renderer, string text, float centerX, float y, float scale, FontAtlas font, Vector4 color)
    {
        var size = renderer.MeasureText2D(text, scale, font);
        renderer.DrawText2D(text, centerX - size.X / 2f, y, scale, font, color);
    }

    private static float DistanceSquared(float x1, float y1, float x2, float y2)
    {
        float dx = x1 - x2, dy = y1 - y2;
        return dx * dx + dy * dy;
    }

    private static float RandomCentered(float min, float max) =>
        min + (max - min) * (Random.Shared.NextSingle() + Random.Shared.NextSingle()) * 0.5f;

    private static float NormalizeAngle(float angle)
    {
        while (angle > MathF.PI) angle -= MathF.PI * 2f;
        while (angle < -MathF.PI) angle += MathF.PI * 2f;
        return angle;
    }

    private static bool Intersects(OrientedRect a, OrientedRect b)
    {
        Vector2[] axes =
        {
            new(MathF.Cos(a.Angle), MathF.Sin(a.Angle)),
            new(-MathF.Sin(a.Angle), MathF.Cos(a.Angle)),
            new(MathF.Cos(b.Angle), MathF.Sin(b.Angle)),
            new(-MathF.Sin(b.Angle), MathF.Cos(b.Angle)),
        };
        var delta = new Vector2(b.X - a.X, b.Y - a.Y);
        foreach (var axis in axes)
        {
            float distance = MathF.Abs(Vector2.Dot(delta, axis));
            float radiusA = a.HalfWidth * MathF.Abs(Vector2.Dot(axis, a.AxisX)) +
                            a.HalfHeight * MathF.Abs(Vector2.Dot(axis, a.AxisY));
            float radiusB = b.HalfWidth * MathF.Abs(Vector2.Dot(axis, b.AxisX)) +
                            b.HalfHeight * MathF.Abs(Vector2.Dot(axis, b.AxisY));
            if (distance > radiusA + radiusB)
                return false;
        }
        return true;
    }

    private readonly record struct OrientedRect(float X, float Y, float Width, float Height, float Angle)
    {
        public float HalfWidth => Width * 0.5f;
        public float HalfHeight => Height * 0.5f;
        public Vector2 AxisX => new(MathF.Cos(Angle), MathF.Sin(Angle));
        public Vector2 AxisY => new(-MathF.Sin(Angle), MathF.Cos(Angle));
    }
}
