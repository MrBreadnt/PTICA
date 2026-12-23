using System.Diagnostics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace PTICA.Rendering;

public sealed class Renderer
{
    public const float DefaultWorldViewWidth = 24f;

    private int _mainProgram;
    private int _vao, _vbo;
    private int _projectionLoc, _useTextureLoc, _textureSamplerLoc;

    private int _w = 1, _h = 1;

    private float _cameraX, _cameraY, _cameraWidth = DefaultWorldViewWidth;
    private bool _inOverlay2D;
    private float _overlayOffsetY;
    private Matrix4 _savedProjection;
    private int _currentTexture = -2;
    private bool _initialized;
    private float[] _vertexData = new float[400000 * 8];
    private int _vertexCount;

    public int[] StainTextures = Array.Empty<int>();

    public int Width => _w;
    public int Height => _h;

    public void Initialize(int width, int height)
    {
        if (_initialized)
            return;

        _w = Math.Max(1, width);
        _h = Math.Max(1, height);
        CompileShaders();
        SetupBuffers();
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.Viewport(0, 0, _w, _h);
        _initialized = true;
        Debug.WriteLine($"[Renderer] Init {_w}x{_h}, GL={GL.GetString(StringName.Version)}");
    }

    public void Shutdown()
    {
        if (!_initialized)
            return;

        try
        {
            GL.DeleteVertexArray(_vao);
            GL.DeleteBuffer(_vbo);
            GL.DeleteProgram(_mainProgram);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Renderer] Shutdown error: {ex.Message}");
        }

        _initialized = false;
    }

    public void Resize(int width, int height)
    {
        if (width > 0 && height > 0)
        {
            _w = width;
            _h = height;
        }
    }

    public void SetWorldCamera(float centerX, float centerY, float worldWidth)
    {
        _cameraX = centerX;
        _cameraY = centerY;
        _cameraWidth = MathF.Max(0.1f, worldWidth);
    }

    public Vector2 ScreenToWorld(float x, float y)
    {
        float halfWidth = _cameraWidth * 0.5f;
        float worldHeight = _cameraWidth * _h / Math.Max(1f, _w);
        return new Vector2(
            _cameraX - halfWidth + x / Math.Max(1f, _w) * _cameraWidth,
            _cameraY - worldHeight * 0.5f + y / Math.Max(1f, _h) * worldHeight);
    }

    public void SetOverlayOffset(float offsetY) => _overlayOffsetY = offsetY;

    public void BeginFrame(float r, float g, float b)
    {
        GL.Viewport(0, 0, _w, _h);
        GL.Disable(EnableCap.DepthTest);
        GL.Disable(EnableCap.CullFace);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.ColorMask(true, true, true, true);
        GL.ClearColor(r, g, b, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        float halfWidth = _cameraWidth * 0.5f;
        float halfHeight = halfWidth * _h / Math.Max(1f, _w);
        _projection = Matrix4.CreateOrthographicOffCenter(
            _cameraX - halfWidth, _cameraX + halfWidth,
            _cameraY + halfHeight, _cameraY - halfHeight, -1f, 1f);

        _vertexCount = 0;
        _currentTexture = -2;
    }

    public void EndFrame() => Flush();

    public void DrawBatch(DrawCommand[] commands, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ref var command = ref commands[i];
            if (command.Type == DrawCommand.CmdSprite)
            {
                float left = command.X - command.Width * 0.5f;
                float top = command.Y - command.Height;
                EmitQuad(left, top, command.Width, command.Height, command.TexId,
                    command.UvScaleX, command.UvScaleY,
                    new Vector4(command.R, command.G, command.B, command.A), command.FlipX);
            }
            else if (command.Type == DrawCommand.CmdRect)
            {
                EmitQuad(command.X, command.Y, command.Width, command.Height, command.TexId,
                    command.UvScaleX, command.UvScaleY,
                    new Vector4(command.R, command.G, command.B, command.A));
            }
            else
            {
                Debug.WriteLine($"[Renderer] Unknown 2D command type {command.Type}");
            }
        }
    }

    public void BeginOverlay2D(int width, int height, Vector4 clearColor)
    {
        Flush();
        _inOverlay2D = true;
        GL.ClearColor(clearColor.X, clearColor.Y, clearColor.Z, clearColor.W);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        _savedProjection = _projection;
        _projection = Matrix4.CreateOrthographicOffCenter(0, width, height, 0, -1, 1);
        _vertexCount = 0;
        _currentTexture = -2;
    }

    public void EndOverlay2D()
    {
        Flush();
        _inOverlay2D = false;
        _overlayOffsetY = 0f;
        _projection = _savedProjection;
        _vertexCount = 0;
        _currentTexture = -2;
    }

    public void DrawRect2D(float x, float y, float width, float height, Vector4 color) =>
        EmitQuad(x, y, width, height, 0, 1f, 1f, color);

    public void DrawQuad2D(float x, float y, float width, float height, int texId, Vector4 color,
        float u0, float v0, float u1, float v1)
    {
        EnsureTexture(texId);
        EmitVertex(x, y, u0, v0, color);
        EmitVertex(x + width, y, u1, v0, color);
        EmitVertex(x + width, y + height, u1, v1, color);
        EmitVertex(x, y, u0, v0, color);
        EmitVertex(x + width, y + height, u1, v1, color);
        EmitVertex(x, y + height, u0, v1, color);
    }

    public void DrawRotatedQuad2D(float centerX, float centerY, float width, float height,
        int texId, Vector4 color, float rotation)
    {
        EnsureTexture(texId);
        float halfWidth = width * 0.5f;
        float halfHeight = height * 0.5f;
        float cos = MathF.Cos(rotation);
        float sin = MathF.Sin(rotation);

        Vector2 Rotate(float x, float y) =>
            new(centerX + x * cos - y * sin, centerY + x * sin + y * cos);

        var topLeft = Rotate(-halfWidth, -halfHeight);
        var topRight = Rotate(halfWidth, -halfHeight);
        var bottomRight = Rotate(halfWidth, halfHeight);
        var bottomLeft = Rotate(-halfWidth, halfHeight);

        EmitVertex(topLeft.X, topLeft.Y, 0f, 0f, color);
        EmitVertex(topRight.X, topRight.Y, 1f, 0f, color);
        EmitVertex(bottomRight.X, bottomRight.Y, 1f, 1f, color);
        EmitVertex(topLeft.X, topLeft.Y, 0f, 0f, color);
        EmitVertex(bottomRight.X, bottomRight.Y, 1f, 1f, color);
        EmitVertex(bottomLeft.X, bottomLeft.Y, 0f, 1f, color);
    }

    public void DrawText2D(string text, float x, float y, float scale, FontAtlas font, Vector4 color)
    {
        float startX = x;
        foreach (var character in text)
        {
            if (character == '\n')
            {
                x = startX;
                y += font.LineHeight * scale;
                continue;
            }

            if (!font.Chars.TryGetValue(character, out var metrics))
                continue;

            DrawQuad2D(x + metrics.OffsetX * scale, y + metrics.OffsetY * scale,
                metrics.Width * scale, metrics.Height * scale,
                font.TextureId, color, metrics.U0, metrics.V0, metrics.U1, metrics.V1);
            x += metrics.Advance * scale;
        }
    }

    public Vector2 MeasureText2D(string text, float scale, FontAtlas font)
    {
        float maxWidth = 0f, currentWidth = 0f, height = font.LineHeight * scale;
        foreach (var character in text)
        {
            if (character == '\n')
            {
                maxWidth = MathF.Max(maxWidth, currentWidth);
                currentWidth = 0f;
                height += font.LineHeight * scale;
                continue;
            }

            if (font.Chars.TryGetValue(character, out var metrics))
                currentWidth += metrics.Advance * scale;
        }

        return new Vector2(MathF.Max(maxWidth, currentWidth), height);
    }

    private Matrix4 _projection;

    private void EmitQuad(float x, float y, float width, float height, int textureId,
        float uvScaleX, float uvScaleY, Vector4 color, bool flipX = false)
    {
        EnsureTexture(textureId);
        float leftU = flipX ? uvScaleX : 0f;
        float rightU = flipX ? 0f : uvScaleX;
        EmitVertex(x, y, leftU, 0f, color);
        EmitVertex(x + width, y, rightU, 0f, color);
        EmitVertex(x + width, y + height, rightU, uvScaleY, color);
        EmitVertex(x, y, leftU, 0f, color);
        EmitVertex(x + width, y + height, rightU, uvScaleY, color);
        EmitVertex(x, y + height, leftU, uvScaleY, color);
    }

    private void EnsureTexture(int textureId)
    {
        if (_currentTexture == textureId)
            return;
        Flush();
        _currentTexture = textureId;
    }

    private void EmitVertex(float x, float y, float u, float v, Vector4 color)
    {
        int offset = _vertexCount * 8;
        if (offset + 8 > _vertexData.Length)
            Array.Resize(ref _vertexData, _vertexData.Length * 2);

        _vertexData[offset] = x;
        _vertexData[offset + 1] = _inOverlay2D ? y + _overlayOffsetY : y;
        _vertexData[offset + 2] = u;
        _vertexData[offset + 3] = v;
        _vertexData[offset + 4] = color.X;
        _vertexData[offset + 5] = color.Y;
        _vertexData[offset + 6] = color.Z;
        _vertexData[offset + 7] = color.W;
        _vertexCount++;
    }

    private void Flush()
    {
        if (_vertexCount == 0)
            return;

        GL.UseProgram(_mainProgram);
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        GL.UniformMatrix4(_projectionLoc, false, ref _projection);
        GL.Uniform1(_useTextureLoc, _currentTexture > 0 ? 1 : 0);
        GL.Uniform1(_textureSamplerLoc, 0);
        GL.ActiveTexture(TextureUnit.Texture0);
        GL.BindTexture(TextureTarget.Texture2D, _currentTexture > 0 ? _currentTexture : 0);

        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, _vertexCount * 8 * sizeof(float),
            _vertexData, BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, _vertexCount);
        GL.BindVertexArray(0);
        _vertexCount = 0;
    }

    private void CompileShaders()
    {
        const string vertexShader = @"
#version 330 core
layout(location = 0) in vec2 aPos;
layout(location = 1) in vec2 aTexCoord;
layout(location = 2) in vec4 aColor;
out vec2 vTexCoord;
out vec4 vColor;
uniform mat4 uProjection;
void main()
{
    vTexCoord = aTexCoord;
    vColor = aColor;
    gl_Position = uProjection * vec4(aPos, 0.0, 1.0);
}";
        const string fragmentShader = @"
#version 330 core
in vec2 vTexCoord;
in vec4 vColor;
out vec4 FragColor;
uniform sampler2D uTexture;
uniform bool uUseTexture;
void main()
{
    vec4 color = vColor;
    if (uUseTexture)
        color *= texture(uTexture, vTexCoord);
    if (color.a < 0.01)
        discard;
    FragColor = color;
}";

        _mainProgram = CreateProgram(vertexShader, fragmentShader);
        _projectionLoc = GL.GetUniformLocation(_mainProgram, "uProjection");
        _useTextureLoc = GL.GetUniformLocation(_mainProgram, "uUseTexture");
        _textureSamplerLoc = GL.GetUniformLocation(_mainProgram, "uTexture");

    }

    private static int CreateProgram(string vertexSource, string fragmentSource)
    {
        int vertex = CompileShader(ShaderType.VertexShader, vertexSource);
        int fragment = CompileShader(ShaderType.FragmentShader, fragmentSource);
        int program = GL.CreateProgram();
        GL.AttachShader(program, vertex);
        GL.AttachShader(program, fragment);
        GL.LinkProgram(program);
        GL.GetProgram(program, GetProgramParameterName.LinkStatus, out int linked);
        if (linked == 0)
            throw new InvalidOperationException($"[Shader] LINK ERROR: {GL.GetProgramInfoLog(program)}");
        GL.DeleteShader(vertex);
        GL.DeleteShader(fragment);
        return program;
    }

    private static int CompileShader(ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);
        GL.GetShader(shader, ShaderParameter.CompileStatus, out int compiled);
        if (compiled == 0)
            throw new InvalidOperationException($"[Shader] {type} ERROR: {GL.GetShaderInfoLog(shader)}");
        return shader;
    }

    private void SetupBuffers()
    {
        _vao = GL.GenVertexArray();
        GL.BindVertexArray(_vao);
        _vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);

        int stride = 8 * sizeof(float);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 2, VertexAttribPointerType.Float, false, stride, 2 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2, 4, VertexAttribPointerType.Float, false, stride, 4 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.BindVertexArray(0);
    }

}
