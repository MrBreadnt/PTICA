using OpenTK.Mathematics;
using PTICA.Core;
using PTICA.Rendering;

namespace PTICA.ViewModels;

public sealed class ShelfSortingMiniGameViewModel : MiniGameViewModel
{
    private const float ShelfWidthFraction = 0.6f;
    private const float PlacementRadius = 100f;
    private const float BoxHeight = 260f;
    private const float LabelWidth = 190f;
    private const float LabelHeight = 88f;

    private sealed record ProductType(string Name, string TexturePath, float Height);
    private sealed record ProductSprite(ProductType Type, int TextureId, float Aspect);

    private sealed class ShelfSlot
    {
        public required int TypeIndex { get; init; }
        public required int Position { get; init; }
        public bool Filled { get; set; }
    }

    private static readonly ProductType[] ProductCatalog =
    {
        new("Раскладушки", AssetPaths.SpritesRoot + "/Props/product_1.png", 240f),
        new("Плееры", AssetPaths.SpritesRoot + "/Props/product_2.png", 176f),
        new("Наушники", AssetPaths.SpritesRoot + "/Props/product_3.png", 272f),
    };

    private readonly List<ProductSprite> _shelves = new(2);
    private readonly List<int> _boxProducts = new(8);
    private readonly List<ShelfSlot> _slots = new(8);
    private readonly float[] _labelRotations = new float[2];
    private readonly bool[] _labelOnLeft = new bool[2];
    private int _boxTexture;
    private float _boxAspect = 1f;
    private int _heldTypeIndex = -1;
    private float _mouseX;
    private float _mouseY;

    protected override Task PrepareCoreAsync()
    {
        if (Assets == null)
            throw new InvalidOperationException("Shelf sorting minigame requires an asset manager.");

        _boxTexture = Assets.LoadTextureOrDefault(AssetPaths.Props.Box, 150, 100, 60);
        _boxAspect = Assets.GetTextureAspect(AssetPaths.Props.Box);

        var typeIndices = Enumerable.Range(0, ProductCatalog.Length).ToList();
        for (int i = 0; i < 2; i++)
        {
            int swapIndex = Random.Shared.Next(i, typeIndices.Count);
            (typeIndices[i], typeIndices[swapIndex]) = (typeIndices[swapIndex], typeIndices[i]);
            var type = ProductCatalog[typeIndices[i]];
            if (!float.IsFinite(type.Height) || type.Height <= 0f)
                throw new InvalidOperationException(
                    $"Product size must be a positive number: '{type.TexturePath}'.");

            var textureId = Assets.LoadTexture(type.TexturePath);
            _shelves.Add(new ProductSprite(type, textureId, Assets.GetTextureAspect(type.TexturePath)));
            _labelOnLeft[i] = Random.Shared.Next(2) == 0;
            _labelRotations[i] = Random.Shared.NextSingle() * 40f - 20f;

            for (int position = 0; position < 4; position++)
            {
                _slots.Add(new ShelfSlot { TypeIndex = i, Position = position });
                _boxProducts.Add(i);
            }
        }

        return Task.CompletedTask;
    }

    public override void Update(float dt, InputState input, int width, int height)
    {
        _mouseX = input.MouseX;
        _mouseY = input.MouseY - OverlayOffsetY;
        if (AsyncState != MiniGameAsyncState.Playing || !input.MouseLeftPressed)
            return;

        if (_heldTypeIndex < 0)
        {
            if (IsInsideBox(_mouseX, _mouseY, width, height) && _boxProducts.Count > 0)
            {
                int productIndex = Random.Shared.Next(_boxProducts.Count);
                _heldTypeIndex = _boxProducts[productIndex];
                _boxProducts.RemoveAt(productIndex);
            }
            return;
        }

        int clickedSlot = FindAvailableSlot(_heldTypeIndex, _mouseX, _mouseY, width, height);
        if (clickedSlot < 0)
        {
            Audio?.PlayEffect(AssetPaths.Audio.InvalidAction);
            return;
        }

        _slots[clickedSlot].Filled = true;
        _heldTypeIndex = -1;
        Audio?.PlayEffect(AssetPaths.Audio.Action);
        if (_slots.All(slot => slot.Filled))
            Finish(true);
    }

    public override void Render(Renderer r, int width, int height, FontAtlas font)
    {
        r.DrawRect2D(0, 0, width, height, new Vector4(0.78f, 0.73f, 0.63f, 1f));

        const string instruction = "Переложи товары на полки · ЛКМ — взять и разместить";
        DrawCenteredText(r, instruction, width / 2f, 20f, 1.8f, font,
            new Vector4(0.08f, 0.08f, 0.08f, 1f));

        for (int shelfIndex = 0; shelfIndex < _shelves.Count; shelfIndex++)
        {
            float shelfY = GetShelfY(shelfIndex, height);
            float shelfWidth = width * ShelfWidthFraction;
            float shelfX = (width - shelfWidth) * 0.5f;

            r.DrawRect2D(shelfX, shelfY + 8f, shelfWidth, 20f,
                new Vector4(0.28f, 0.17f, 0.09f, 1f));
            r.DrawRect2D(shelfX, shelfY, shelfWidth, 14f,
                new Vector4(0.58f, 0.36f, 0.19f, 1f));

            DrawProductLabel(r, font, shelfIndex, shelfY, width);

            for (int position = 0; position < 4; position++)
            {
                var slot = _slots.FirstOrDefault(candidate =>
                    candidate.TypeIndex == shelfIndex && candidate.Position == position);
                if (slot?.Filled != true)
                    continue;

                var sprite = _shelves[shelfIndex];
                GetProductSize(sprite, width, out float itemWidth, out float itemHeight);
                float slotX = GetSlotX(position, width, shelfWidth);
                r.DrawQuad2D(
                    slotX - itemWidth * 0.5f,
                    shelfY - itemHeight - 3f,
                    itemWidth, itemHeight, sprite.TextureId, Vector4.One, 0f, 0f, 1f, 1f);
            }
        }

        GetBoxSize(width, out float boxWidth, out float boxHeight);
        r.DrawQuad2D((width - boxWidth) * 0.5f, height - boxHeight * 0.5f,
            boxWidth, boxHeight, _boxTexture, Vector4.One, 0f, 0f, 1f, 1f);

        if (_heldTypeIndex >= 0)
        {
            var sprite = _shelves[_heldTypeIndex];
            GetProductSize(sprite, width, out float itemWidth, out float itemHeight);
            r.DrawQuad2D(_mouseX - itemWidth * 0.5f, _mouseY - itemHeight * 0.5f,
                itemWidth, itemHeight, sprite.TextureId, Vector4.One, 0f, 0f, 1f, 1f);
        }
    }

    private void DrawProductLabel(Renderer renderer, FontAtlas font, int shelfIndex, float shelfY, int width)
    {
        float centerX = _labelOnLeft[shelfIndex] ? width * 0.16f : width * 0.84f;
        float centerY = shelfY - 46f;
        float rotation = _labelRotations[shelfIndex] * MathF.PI / 180f;
        renderer.DrawRotatedQuad2D(centerX, centerY, LabelWidth, LabelHeight, 0,
            new Vector4(1f, 1f, 1f, 1f), rotation);

        string text = _shelves[shelfIndex].Type.Name;
        var textSize = renderer.MeasureText2D(text, 2.4f, font);
        float scale = MathF.Min(2.4f, (LabelWidth - 18f) / textSize.X);
        textSize = renderer.MeasureText2D(text, scale, font);
        renderer.DrawText2D(text, centerX - textSize.X * 0.5f, centerY - textSize.Y * 0.5f,
            scale, font, new Vector4(0.1f, 0.1f, 0.1f, 1f));
    }

    private int FindAvailableSlot(int typeIndex, float x, float y, int width, int height)
    {
        float shelfWidth = width * ShelfWidthFraction;
        float slotSpacing = shelfWidth * 0.76f / 3f;
        float placementRadius = MathF.Min(PlacementRadius, slotSpacing * 0.45f);
        float nearestDistanceSquared = placementRadius * placementRadius;
        int nearestSlot = -1;

        for (int i = 0; i < _slots.Count; i++)
        {
            var slot = _slots[i];
            if (slot.TypeIndex != typeIndex || slot.Filled)
                continue;

            float anchorX = GetSlotX(slot.Position, width, shelfWidth);
            var sprite = _shelves[typeIndex];
            GetProductSize(sprite, width, out _, out float itemHeight);
            float anchorY = GetShelfY(typeIndex, height) - itemHeight * 0.5f - 3f;
            float dx = x - anchorX;
            float dy = y - anchorY;
            float distanceSquared = dx * dx + dy * dy;
            if (distanceSquared <= nearestDistanceSquared)
            {
                nearestDistanceSquared = distanceSquared;
                nearestSlot = i;
            }
        }

        return nearestSlot;
    }

    private bool IsInsideBox(float x, float y, int width, int height)
    {
        GetBoxSize(width, out float boxWidth, out float boxHeight);
        return x >= (width - boxWidth) * 0.5f && x <= (width + boxWidth) * 0.5f &&
               y >= height - boxHeight * 0.5f && y <= height;
    }

    private void GetBoxSize(int width, out float boxWidth, out float boxHeight)
    {
        boxHeight = BoxHeight;
        boxWidth = boxHeight * _boxAspect;
        float maxWidth = width * 0.9f;
        if (boxWidth > maxWidth)
        {
            float scale = maxWidth / boxWidth;
            boxWidth *= scale;
            boxHeight *= scale;
        }
    }

    private static float GetShelfY(int shelfIndex, int height) =>
        height * (shelfIndex == 0 ? 0.38f : 0.79f);

    private static float GetSlotX(int position, int width, float shelfWidth) =>
        width * 0.5f - shelfWidth * 0.38f +
        position * (shelfWidth * 0.76f / 3f);

    private static void GetProductSize(ProductSprite sprite, int screenWidth, out float width, out float height)
    {
        height = sprite.Type.Height;
        width = height * sprite.Aspect;
        float maxWidth = screenWidth * ShelfWidthFraction * 0.76f / 3f * 0.92f;
        if (width > maxWidth)
        {
            float scale = maxWidth / width;
            width *= scale;
            height *= scale;
        }
    }

    private static void DrawCenteredText(
        Renderer renderer, string text, float centerX, float y, float scale, FontAtlas font, Vector4 color)
    {
        var size = renderer.MeasureText2D(text, scale, font);
        renderer.DrawText2D(text, centerX - size.X * 0.5f, y, scale, font, color);
    }
}
