using System.Diagnostics;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace PTICA.Rendering;

// Класс Renderer: OpenGL-рендеринг сцены и интерфейса.
public sealed class Renderer
{
    private Matrix4 _savedView, _savedProj;

    private int _mainProgram, _screenProgram;
    private int _vao, _vbo, _screenVao;

    private int _viewLoc, _projLoc, _modelLoc, _colorMulLoc;
    private int _lightDirLoc, _lightColorLoc, _ambientLoc;
    private int _lightingMixLoc, _alphaCutoffLoc;
    private int _useTextureLoc, _textureSamplerLoc;
    private int _screenTexLoc;


    private int _fbo, _fboTex, _fboDepth;
    private bool _pixelArt;
    private bool _fboDirty;
    private int _renderW = 320, _renderH = 240;


    private Vector3 _eye = new(0, 28, 40);
    private Vector3 _target = new(0, 1, 0);




    private Vector3 _lightDir = new(0.4f, 1.0f, 0.6f);
    private Vector3 _lightColor = new(1.0f, 0.97f, 0.9f);
    private Vector3 _ambient = new(0.25f, 0.25f, 0.25f);

    private Matrix4 _viewMatrix;
    private Matrix4 _projMatrix;


    private int _w = 1, _h = 1;
    private int _currentRenderW = 1, _currentRenderH = 1;
    private int _savedFbo = -1;


    // Класс GpuModel: основной элемент проекта.
    private sealed class GpuModel
    {
        public int Vao, Vbo, Ebo;
        public int IndexCount;
    }
    private readonly List<GpuModel> _models = new();


    private float[] _vertexData = new float[400000 * 12];
    private int _vertexCount;


    private int _currentTexture = -2;
    private bool _currentBlend;
    private bool _currentDepthWrite = true;
    private float _currentLighting = 1f;
    private float _currentAlphaCutoff;

    private bool _initialized;
    private bool _inOverlay2D;
    private float _overlayOffsetY;



    public int RadialTexture;
    public int[] StainTextures = Array.Empty<int>();

    // Функция SetOverlayOffset: выполняет значимую функцию компонента.
    public void SetOverlayOffset(float offsetY) => _overlayOffsetY = offsetY;
    // Функция Initialize: инициализирует компонент.
    public void Initialize(int width, int height)
    {
        if (_initialized) return;

        _w = Math.Max(1, width);
        _h = Math.Max(1, height);

        CompileShaders();
        SetupBuffers();

        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);
        GL.Disable(EnableCap.CullFace);
        GL.FrontFace(FrontFaceDirection.Ccw);

        GL.Viewport(0, 0, _w, _h);
        _initialized = true;

        Debug.WriteLine($"[Renderer] Init {_w}x{_h}, GL={GL.GetString(StringName.Version)}");
    }

    // Функция Shutdown: освобождает ресурсы.
    public void Shutdown()
    {
        if (!_initialized) return;
        try
        {
            DestroyRenderTarget();

            foreach (var m in _models)
            {
                GL.DeleteVertexArray(m.Vao);
                GL.DeleteBuffer(m.Vbo);
                GL.DeleteBuffer(m.Ebo);
            }
            _models.Clear();

            GL.DeleteVertexArray(_vao);
            GL.DeleteBuffer(_vbo);
            GL.DeleteVertexArray(_screenVao);
            GL.DeleteProgram(_mainProgram);
            GL.DeleteProgram(_screenProgram);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[Renderer] Shutdown error: {ex.Message}");
        }
        _initialized = false;
    }

    // Функция Resize: выполняет значимую функцию компонента.
    public void Resize(int w, int h)
    {
        if (w > 0 && h > 0) { _w = w; _h = h; }
    }

    // Функция SetCamera: выполняет значимую функцию компонента.
    public void SetCamera(Vector3 eye, Vector3 target)
    {
        _eye = eye;
        _target = target;
    }



    // Функция SetLight: выполняет значимую функцию компонента.
    public void SetLight(Vector3 dir, Vector3 color)
    {
        _lightDir = dir;
        _lightColor = color;
    }

    // Функция SetAmbient: выполняет значимую функцию компонента.
    public void SetAmbient(Vector3 ambient) => _ambient = ambient;

    // Функция SetPixelArtMode: выполняет значимую функцию компонента.
    public void SetPixelArtMode(bool enabled)
    {
        if (_pixelArt == enabled) return;
        _pixelArt = enabled;
        _fboDirty = true;
    }

    // Функция IsPixelArtMode: выполняет значимую функцию компонента.
    public bool IsPixelArtMode() => _pixelArt;

    // Функция SetRenderResolution: выполняет значимую функцию компонента.
    public void SetRenderResolution(int w, int h)
    {
        if (w <= 0 || h <= 0) return;
        _renderW = w;
        _renderH = h;
        if (_pixelArt) _fboDirty = true;
    }





    // Функция AddModel: выполняет значимую функцию компонента.
    public int AddModel(ModelData m)
    {
        var gpu = new GpuModel();
        int vc = m.VertexCount;
        bool hasN = m.Normals.Length >= vc * 3;
        bool hasU = m.Uvs.Length >= vc * 2;

        var data = new float[vc * 12];
        for (int i = 0; i < vc; i++)
        {
            int o = i * 12;
            data[o + 0] = m.Vertices[i * 3 + 0];
            data[o + 1] = m.Vertices[i * 3 + 1];
            data[o + 2] = m.Vertices[i * 3 + 2];
            data[o + 3] = hasN ? m.Normals[i * 3 + 0] : 0f;
            data[o + 4] = hasN ? m.Normals[i * 3 + 1] : 1f;
            data[o + 5] = hasN ? m.Normals[i * 3 + 2] : 0f;
            data[o + 6] = hasU ? m.Uvs[i * 2 + 0] : 0f;
            data[o + 7] = hasU ? m.Uvs[i * 2 + 1] : 0f;
            data[o + 8] = 1f;
            data[o + 9] = 1f;
            data[o + 10] = 1f;
            data[o + 11] = 1f;
        }

        gpu.Vao = GL.GenVertexArray();
        GL.BindVertexArray(gpu.Vao);

        gpu.Vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, gpu.Vbo);
        GL.BufferData(BufferTarget.ArrayBuffer, data.Length * sizeof(float),
            data, BufferUsageHint.StaticDraw);

        int stride = 12 * sizeof(float);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, stride, 8 * sizeof(float));
        GL.EnableVertexAttribArray(3);

        gpu.Ebo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, gpu.Ebo);
        var indices = new uint[m.Indices.Length];
        for (int i = 0; i < indices.Length; i++) indices[i] = (uint)m.Indices[i];
        GL.BufferData(BufferTarget.ElementArrayBuffer, indices.Length * sizeof(uint),
            indices, BufferUsageHint.StaticDraw);

        GL.BindVertexArray(0);

        gpu.IndexCount = m.IndexCount;
        _models.Add(gpu);
        return _models.Count - 1;
    }





    // Функция BeginFrame: выполняет значимую функцию компонента.
    public void BeginFrame(float r, float g, float b)
    {
        GL.GetInteger(GetPName.FramebufferBinding, out int currentFbo);
        _savedFbo = currentFbo;

        if (_fboDirty)
        {
            if (_pixelArt) CreateRenderTarget(_renderW, _renderH);
            else if (_fbo != 0) DestroyRenderTarget();
            _fboDirty = false;
        }

        if (_pixelArt && _fbo != 0)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            GL.Viewport(0, 0, _renderW, _renderH);
            _currentRenderW = _renderW;
            _currentRenderH = _renderH;
        }
        else
        {
            GL.Viewport(0, 0, _w, _h);
            _currentRenderW = _w;
            _currentRenderH = _h;
        }

        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);
        GL.DepthMask(true);
        GL.Disable(EnableCap.CullFace);
        GL.Disable(EnableCap.Blend);
        GL.Disable(EnableCap.ScissorTest);
        GL.ColorMask(true, true, true, true);

        GL.ClearDepth(1.0);
        GL.ClearColor(r, g, b, 1.0f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);

        _viewMatrix = Matrix4.LookAt(_eye, _target, Vector3.UnitY);
        _projMatrix = Matrix4.CreatePerspectiveFieldOfView(
            MathHelper.DegreesToRadians(60f),
            (float)_currentRenderW / Math.Max(1, _currentRenderH),
            0.1f, 200f);

        _vertexCount = 0;
        _currentTexture = -2;
    }

    // Функция EndFrame: выполняет значимую функцию компонента.
    public void EndFrame()
    {
        Flush();

        if (_pixelArt && _fbo != 0)
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, _savedFbo);
            GL.Viewport(0, 0, _w, _h);

            GL.Disable(EnableCap.DepthTest);
            GL.Disable(EnableCap.CullFace);
            GL.Disable(EnableCap.Blend);
            GL.DepthMask(false);

            GL.UseProgram(_screenProgram);

            GL.Uniform1(_screenTexLoc, 0);
            if (_screenGameResLoc >= 0) GL.Uniform2(_screenGameResLoc, (float)_renderW, (float)_renderH);
            if (_screenScanlineLoc >= 0) GL.Uniform1(_screenScanlineLoc, ScanlineIntensity);
            if (_screenVignetteLoc >= 0) GL.Uniform1(_screenVignetteLoc, VignetteStrength);
            if (_screenAberrationLoc >= 0) GL.Uniform1(_screenAberrationLoc, ChromaticAberration);

            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, _fboTex);

            GL.BindVertexArray(_screenVao);
            GL.DrawArrays(PrimitiveType.TriangleStrip, 0, 4);
            GL.BindVertexArray(0);

            GL.Enable(EnableCap.DepthTest);
            GL.DepthMask(true);
        }
    }

    // Функция DrawBatch: выполняет значимую функцию компонента.
    public void DrawBatch(DrawCommand[] cmds, int count)
    {
        for (int i = 0; i < count; i++)
        {
            ref var c = ref cmds[i];
            switch (c.Type)
            {
                case DrawCommand.CmdCube: EmitCube(ref c); break;
                case DrawCommand.CmdSprite: EmitSprite(ref c); break;
                case DrawCommand.CmdGround: EmitGround(ref c); break;
                case DrawCommand.CmdModel: EmitModel(ref c); break;
                case DrawCommand.CmdBillboard: EmitBillboard(ref c); break;
                default:
                    Debug.WriteLine($"[Renderer] Unknown command type {c.Type}");
                    break;
            }
        }
    }





    // Функция EnsureState: выполняет значимую функцию компонента.
    private void EnsureState(int tex, bool blend, bool depthWrite, float lighting, float alphaCutoff)
    {
        if (_currentTexture == tex && _currentBlend == blend &&
            _currentDepthWrite == depthWrite && _currentLighting == lighting &&
            _currentAlphaCutoff == alphaCutoff)
            return;

        Flush();
        _currentTexture = tex;
        _currentBlend = blend;
        _currentDepthWrite = depthWrite;
        _currentLighting = lighting;
        _currentAlphaCutoff = alphaCutoff;
    }

    // Функция UploadCommonUniforms: выполняет значимую функцию компонента.
    private void UploadCommonUniforms(Matrix4 modelMatrix, Vector4 colorMul)
    {
        GL.UniformMatrix4(_viewLoc, false, ref _viewMatrix);
        GL.UniformMatrix4(_projLoc, false, ref _projMatrix);
        GL.UniformMatrix4(_modelLoc, false, ref modelMatrix);
        GL.Uniform4(_colorMulLoc, colorMul);
        GL.Uniform3(_lightDirLoc, _lightDir);
        GL.Uniform3(_lightColorLoc, _lightColor);
        GL.Uniform3(_ambientLoc, _ambient);
        GL.Uniform1(_lightingMixLoc, _currentLighting);
        GL.Uniform1(_alphaCutoffLoc, _currentAlphaCutoff);
    }

    // Функция Flush: выполняет значимую функцию компонента.
    private void Flush()
    {
        if (_vertexCount == 0) return;

        GL.UseProgram(_mainProgram);

        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);
        GL.DepthMask(_currentDepthWrite);
        GL.Disable(EnableCap.CullFace);

        if (_currentBlend)
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        }
        else
        {
            GL.Disable(EnableCap.Blend);
        }

        UploadCommonUniforms(Matrix4.Identity, Vector4.One);

        if (_currentTexture <= 0)
        {
            GL.Uniform1(_useTextureLoc, 0);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }
        else
        {
            GL.Uniform1(_useTextureLoc, 1);
            GL.Uniform1(_textureSamplerLoc, 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, _currentTexture);
        }

        GL.BindVertexArray(_vao);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);
        GL.BufferData(BufferTarget.ArrayBuffer,
            _vertexCount * 12 * sizeof(float),
            _vertexData,
            BufferUsageHint.StreamDraw);

        GL.DrawArrays(PrimitiveType.Triangles, 0, _vertexCount);
        GL.BindVertexArray(0);
        _vertexCount = 0;
    }





    // Функция EmitCube: выполняет значимую функцию компонента.
    private void EmitCube(ref DrawCommand c)
    {
        bool transparent = c.A < 1.0f;
        EnsureState(0, transparent, !transparent, 1.0f, 0f);

        var color = new Vector4(c.R, c.G, c.B, c.A);
        var t = new Vector3(c.X, c.Y, c.Z);
        var rot = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(c.Rx))
                * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(c.Ry))
                * Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(c.Rz));


        float sx = c.SizeX > 0f ? c.SizeX : c.Size;
        float sy = c.SizeY > 0f ? c.SizeY : c.Size;
        float sz = c.SizeZ > 0f ? c.SizeZ : c.Size;

        Vector3 nx = rot.Column0.Xyz, ny = rot.Column1.Xyz, nz = rot.Column2.Xyz;
        Vector3 ex = nx * (sx * 0.5f), ey = ny * (sy * 0.5f), ez = nz * (sz * 0.5f);

        Vector3 b0 = t - ex - ey - ez;
        Vector3 b1 = t + ex - ey - ez;
        Vector3 b2 = t + ex + ey - ez;
        Vector3 b3 = t - ex + ey - ez;
        Vector3 b4 = t - ex - ey + ez;
        Vector3 b5 = t + ex - ey + ez;
        Vector3 b6 = t + ex + ey + ez;
        Vector3 b7 = t - ex + ey + ez;

        EmitQuad(b4, b5, b6, b7, nz, color);
        EmitQuad(b1, b0, b3, b2, -nz, color);
        EmitQuad(b5, b1, b2, b6, nx, color);
        EmitQuad(b0, b4, b7, b3, -nx, color);
        EmitQuad(b7, b6, b2, b3, ny, color);
        EmitQuad(b0, b1, b5, b4, -ny, color);
    }

    // Функция EmitQuad: выполняет значимую функцию компонента.
    private void EmitQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector4 color)
    {
        EmitVertex(a, n, 0, 0, color);
        EmitVertex(b, n, 0, 0, color);
        EmitVertex(c, n, 0, 0, color);
        EmitVertex(a, n, 0, 0, color);
        EmitVertex(c, n, 0, 0, color);
        EmitVertex(d, n, 0, 0, color);
    }





    // Функция EmitGround: выполняет значимую функцию компонента.
    private void EmitGround(ref DrawCommand c)
    {

        bool transparent = c.A < 1.0f;
        EnsureState(c.TexId, transparent, !transparent, 1.0f, 0f);

        var color = new Vector4(c.R, c.G, c.B, c.A);
        var n = Vector3.UnitY;
        float s = c.Size;
        float X = c.X, Z = c.Z;

        float uA, uB, vA, vB;
        if (c.Aspect < 0f)
        {

            uA = 0f; uB = 1f;
            vA = 0f; vB = 1f;
        }
        else
        {

            float tile = c.Aspect > 0f ? c.Aspect : 1f;
            float uvScale = 1f / tile;
            uA = -s * uvScale; uB = s * uvScale;
            vA = -s * uvScale; vB = s * uvScale;
        }

        EmitVertex(new Vector3(X - s, c.Y, Z - s), n, uA, vA, color);
        EmitVertex(new Vector3(X + s, c.Y, Z - s), n, uB, vA, color);
        EmitVertex(new Vector3(X + s, c.Y, Z + s), n, uB, vB, color);
        EmitVertex(new Vector3(X - s, c.Y, Z - s), n, uA, vA, color);
        EmitVertex(new Vector3(X + s, c.Y, Z + s), n, uB, vB, color);
        EmitVertex(new Vector3(X - s, c.Y, Z + s), n, uA, vB, color);
    }





    // Функция EmitSprite: выполняет значимую функцию компонента.
    private void EmitSprite(ref DrawCommand c)
    {
        EnsureState(c.TexId, blend: true, depthWrite: false, lighting: 0f, alphaCutoff: 0f);

        var color = new Vector4(1f, 1f, 1f, c.A);
        var n = Vector3.UnitZ;
        float hw = c.Size * 0.5f;
        float y = c.Size * 0.5f;

        var p0 = new Vector3(c.X - hw, y - hw, c.Z);
        var p1 = new Vector3(c.X + hw, y - hw, c.Z);
        var p2 = new Vector3(c.X + hw, y + hw, c.Z);
        var p3 = new Vector3(c.X - hw, y + hw, c.Z);

        EmitVertex(p0, n, 0, 1, color);
        EmitVertex(p1, n, 1, 1, color);
        EmitVertex(p2, n, 1, 0, color);
        EmitVertex(p0, n, 0, 1, color);
        EmitVertex(p2, n, 1, 0, color);
        EmitVertex(p3, n, 0, 0, color);
    }





    // Функция EmitBillboard: выполняет значимую функцию компонента.
    private void EmitBillboard(ref DrawCommand c)
    {
        EnsureState(c.TexId, blend: true, depthWrite: false, lighting: 0f, alphaCutoff: 0.5f);

        var center = new Vector3(c.X, c.Y + c.Size * 0.5f, c.Z);

        var toCam = _eye - center;
        toCam.Y = 0f;
        if (toCam.LengthSquared < 1e-6f) toCam = Vector3.UnitZ;
        toCam.Normalize();

        Vector3 right = Vector3.Cross(Vector3.UnitY, toCam).Normalized();
        Vector3 up = Vector3.UnitY;

        float hh = c.Size * 0.5f;
        float hw = hh * (c.Aspect > 0f ? c.Aspect : 1f);

        var p0 = center - right * hw - up * hh;
        var p1 = center + right * hw - up * hh;
        var p2 = center + right * hw + up * hh;
        var p3 = center - right * hw + up * hh;

        var color = new Vector4(1f, 1f, 1f, c.A);
        var n = toCam;

        EmitVertex(p0, n, 0, 1, color);
        EmitVertex(p1, n, 1, 1, color);
        EmitVertex(p2, n, 1, 0, color);
        EmitVertex(p0, n, 0, 1, color);
        EmitVertex(p2, n, 1, 0, color);
        EmitVertex(p3, n, 0, 0, color);
    }





    // Функция EmitModel: выполняет значимую функцию компонента.
    private void EmitModel(ref DrawCommand c)
    {
        if (c.ModelId < 0 || c.ModelId >= _models.Count)
        {
            Debug.WriteLine($"[Renderer] Invalid model id {c.ModelId}");
            return;
        }
        var m = _models[c.ModelId];

        Flush();

        bool transparent = c.A < 1.0f;

        GL.UseProgram(_mainProgram);
        GL.Enable(EnableCap.DepthTest);
        GL.DepthFunc(DepthFunction.Less);
        GL.DepthMask(!transparent);
        GL.Disable(EnableCap.CullFace);

        if (transparent)
        {
            GL.Enable(EnableCap.Blend);
            GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        }
        else
        {
            GL.Disable(EnableCap.Blend);
        }

        _currentLighting = 1.0f;
        _currentAlphaCutoff = 0.5f;

        var modelMatrix = Matrix4.CreateRotationX(MathHelper.DegreesToRadians(c.Rx))
                        * Matrix4.CreateRotationY(MathHelper.DegreesToRadians(c.Ry))
                        * Matrix4.CreateRotationZ(MathHelper.DegreesToRadians(c.Rz))
                        * Matrix4.CreateScale(c.Size)
                        * Matrix4.CreateTranslation(c.X, c.Y, c.Z);

        UploadCommonUniforms(modelMatrix, new Vector4(c.R, c.G, c.B, c.A));

        if (c.TexId > 0)
        {
            GL.Uniform1(_useTextureLoc, 1);
            GL.Uniform1(_textureSamplerLoc, 0);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.BindTexture(TextureTarget.Texture2D, c.TexId);
        }
        else
        {
            GL.Uniform1(_useTextureLoc, 0);
            GL.BindTexture(TextureTarget.Texture2D, 0);
        }

        GL.BindVertexArray(m.Vao);
        GL.DrawElements(PrimitiveType.Triangles, m.IndexCount, DrawElementsType.UnsignedInt, 0);
        GL.BindVertexArray(0);

        _currentTexture = -2;
        _currentBlend = false;
        _currentDepthWrite = true;
        _currentLighting = 1f;
        _currentAlphaCutoff = 0f;
    }





    // Функция EmitVertex: выполняет значимую функцию компонента.
    private void EmitVertex(Vector3 pos, Vector3 normal, float u, float v, Vector4 color)
    {
        int offset = _vertexCount * 12;
        if (offset + 12 > _vertexData.Length)
            Array.Resize(ref _vertexData, _vertexData.Length * 2);
        if (_inOverlay2D) pos.Y += _overlayOffsetY;
        _vertexData[offset + 0] = pos.X;
        _vertexData[offset + 1] = pos.Y;
        _vertexData[offset + 2] = pos.Z;
        _vertexData[offset + 3] = normal.X;
        _vertexData[offset + 4] = normal.Y;
        _vertexData[offset + 5] = normal.Z;
        _vertexData[offset + 6] = u;
        _vertexData[offset + 7] = v;
        _vertexData[offset + 8] = color.X;
        _vertexData[offset + 9] = color.Y;
        _vertexData[offset + 10] = color.Z;
        _vertexData[offset + 11] = color.W;

        _vertexCount++;
    }





    // Функция CreateRenderTarget: выполняет значимую функцию компонента.
    private void CreateRenderTarget(int w, int h)
    {
        GL.GetInteger(GetPName.FramebufferBinding, out int savedFbo);

        if (_fbo != 0) { GL.DeleteFramebuffer(_fbo); _fbo = 0; }
        if (_fboTex != 0) { GL.DeleteTexture(_fboTex); _fboTex = 0; }
        if (_fboDepth != 0) { GL.DeleteRenderbuffer(_fboDepth); _fboDepth = 0; }

        _fboTex = GL.GenTexture();
        GL.BindTexture(TextureTarget.Texture2D, _fboTex);
        GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba,
            w, h, 0, OpenTK.Graphics.OpenGL4.PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Nearest);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);

        _fboDepth = GL.GenRenderbuffer();
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, _fboDepth);
        GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer, RenderbufferStorage.DepthComponent24, w, h);

        _fbo = GL.GenFramebuffer();
        GL.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        GL.FramebufferTexture2D(FramebufferTarget.Framebuffer,
            FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, _fboTex, 0);
        GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,
            FramebufferAttachment.DepthAttachment, RenderbufferTarget.Renderbuffer, _fboDepth);

        var status = GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        Debug.WriteLine($"[FBO] Created {w}x{h}, status={status}");

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, savedFbo);
        GL.BindTexture(TextureTarget.Texture2D, 0);
        GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer, 0);
    }

    // Функция DestroyRenderTarget: выполняет значимую функцию компонента.
    private void DestroyRenderTarget()
    {
        GL.GetInteger(GetPName.FramebufferBinding, out int savedFbo);

        if (_fbo != 0) { GL.DeleteFramebuffer(_fbo); _fbo = 0; }
        if (_fboTex != 0) { GL.DeleteTexture(_fboTex); _fboTex = 0; }
        if (_fboDepth != 0) { GL.DeleteRenderbuffer(_fboDepth); _fboDepth = 0; }

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, savedFbo);
    }





    // Функция CompileShaders: выполняет значимую функцию компонента.
    private void CompileShaders()
    {
        const string vs = @"
            #version 330 core
            layout(location = 0) in vec3 aPos;
            layout(location = 1) in vec3 aNormal;
            layout(location = 2) in vec2 aTexCoord;
            layout(location = 3) in vec4 aColor;

            out vec3 vNormal;
            out vec2 vTexCoord;
            out vec4 vColor;

            uniform mat4 uView;
            uniform mat4 uProjection;
            uniform mat4 uModel;
            uniform vec4 uColorMul;

            void main()
            {
                vec4 world = uModel * vec4(aPos, 1.0);
                vNormal   = mat3(uModel) * aNormal;
                vTexCoord = aTexCoord;
                vColor    = aColor * uColorMul;
                gl_Position = uProjection * uView * world;
            }";

        const string fs = @"
            #version 330 core
            in vec3 vNormal;
            in vec2 vTexCoord;
            in vec4 vColor;
            out vec4 FragColor;

            uniform sampler2D uTexture;
            uniform bool  uUseTexture;
            uniform vec3  uLightDir;
            uniform vec3  uLightColor;
            uniform vec3  uAmbient;
            uniform float uLightingMix;
            uniform float uAlphaCutoff;

            void main()
            {
                vec4 color = vColor;

                if (uUseTexture) {
                    vec4 tex = texture(uTexture, vTexCoord);
                    if (tex.a < uAlphaCutoff) discard;
                    color *= tex;
                } else {
                    if (color.a < uAlphaCutoff) discard;
                }

                vec3 N = normalize(vNormal);
                vec3 L = normalize(uLightDir);
                float diff = max(dot(N, L), 0.0);

                vec3 lit = color.rgb * (uAmbient + uLightColor * diff);
                vec3 finalColor = mix(color.rgb, lit, uLightingMix);
                FragColor = vec4(finalColor, color.a);
            }";

        _mainProgram = CreateProgram(vs, fs);
        _viewLoc = GL.GetUniformLocation(_mainProgram, "uView");
        _projLoc = GL.GetUniformLocation(_mainProgram, "uProjection");
        _modelLoc = GL.GetUniformLocation(_mainProgram, "uModel");
        _colorMulLoc = GL.GetUniformLocation(_mainProgram, "uColorMul");
        _lightDirLoc = GL.GetUniformLocation(_mainProgram, "uLightDir");
        _lightColorLoc = GL.GetUniformLocation(_mainProgram, "uLightColor");
        _ambientLoc = GL.GetUniformLocation(_mainProgram, "uAmbient");
        _lightingMixLoc = GL.GetUniformLocation(_mainProgram, "uLightingMix");
        _alphaCutoffLoc = GL.GetUniformLocation(_mainProgram, "uAlphaCutoff");
        _useTextureLoc = GL.GetUniformLocation(_mainProgram, "uUseTexture");
        _textureSamplerLoc = GL.GetUniformLocation(_mainProgram, "uTexture");

        const string svs = @"
#version 330 core
out vec2 vUV;
void main()
{
    vec2 p[4] = vec2[](vec2(-1,-1), vec2(1,-1), vec2(-1,1), vec2(1,1));
    vec2 pos = p[gl_VertexID];
    vUV = pos * 0.5 + 0.5;
    gl_Position = vec4(pos, 0, 1);
}";

        const string sfs = @"
#version 330 core
in vec2 vUV;
out vec4 FragColor;

uniform sampler2D uScreen;
uniform vec2 uGameRes;
uniform float uScanline;
uniform float uVignette;
uniform float uAberration;

void main()
{
    vec2 uv = vUV;
    vec2 res = max(uGameRes, vec2(1.0, 1.0));
    float ab = uAberration / res.x;
    vec3 col;
    col.r = texture(uScreen, uv + vec2(ab, 0.0)).r;
    col.g = texture(uScreen, uv).g;
    col.b = texture(uScreen, uv - vec2(ab, 0.0)).b;
    float texY = uv.y * res.y;
    float line = mod(floor(texY), 2.0);
    float sl = mix(1.0, 1.0 - clamp(uScanline, 0.0, 1.0), line);
    col *= sl;
    vec2 d = uv - 0.5;
    float vig = 1.0 - dot(d, d) * clamp(uVignette, 0.0, 1.0) * 2.0;
    vig = clamp(vig, 0.0, 1.0);
    col *= vig;
    FragColor = vec4(col, 1.0);
}";

        _screenProgram = CreateProgram(svs, sfs);
        _screenTexLoc = GL.GetUniformLocation(_screenProgram, "uScreen");
        _screenGameResLoc = GL.GetUniformLocation(_screenProgram, "uGameRes");
        _screenScanlineLoc = GL.GetUniformLocation(_screenProgram, "uScanline");
        _screenVignetteLoc = GL.GetUniformLocation(_screenProgram, "uVignette");
        _screenAberrationLoc = GL.GetUniformLocation(_screenProgram, "uAberration");
    }
    private int _screenGameResLoc, _screenScanlineLoc, _screenVignetteLoc, _screenAberrationLoc;

    public float ScanlineIntensity = 0.05f;
    public float VignetteStrength = 0.20f;
    public float ChromaticAberration = 0.90f;
    // Функция CreateProgram: выполняет значимую функцию компонента.
    private static int CreateProgram(string vSrc, string fSrc)
    {
        int v = GL.CreateShader(ShaderType.VertexShader);
        GL.ShaderSource(v, vSrc);
        GL.CompileShader(v);
        CheckShader(v, "VERTEX");

        int f = GL.CreateShader(ShaderType.FragmentShader);
        GL.ShaderSource(f, fSrc);
        GL.CompileShader(f);
        CheckShader(f, "FRAGMENT");

        int p = GL.CreateProgram();
        GL.AttachShader(p, v);
        GL.AttachShader(p, f);
        GL.LinkProgram(p);
        GL.GetProgram(p, GetProgramParameterName.LinkStatus, out int ok);
        if (ok == 0)
            Debug.WriteLine($"[Shader] LINK ERROR: {GL.GetProgramInfoLog(p)}");

        GL.DeleteShader(v);
        GL.DeleteShader(f);
        return p;
    }

    // Функция CheckShader: выполняет значимую функцию компонента.
    private static void CheckShader(int s, string t)
    {
        GL.GetShader(s, ShaderParameter.CompileStatus, out int ok);
        if (ok == 0)
            Debug.WriteLine($"[Shader] {t} ERROR: {GL.GetShaderInfoLog(s)}");
    }





    // Функция SetupBuffers: выполняет значимую функцию компонента.
    private void SetupBuffers()
    {
        _vao = GL.GenVertexArray();
        GL.BindVertexArray(_vao);

        _vbo = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vbo);

        int stride = 12 * sizeof(float);
        GL.VertexAttribPointer(0, 3, VertexAttribPointerType.Float, false, stride, 0);
        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(1, 3, VertexAttribPointerType.Float, false, stride, 3 * sizeof(float));
        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(2, 2, VertexAttribPointerType.Float, false, stride, 6 * sizeof(float));
        GL.EnableVertexAttribArray(2);
        GL.VertexAttribPointer(3, 4, VertexAttribPointerType.Float, false, stride, 8 * sizeof(float));
        GL.EnableVertexAttribArray(3);

        GL.BindVertexArray(0);

        _screenVao = GL.GenVertexArray();
    }

    public int Width => _w;
    public int Height => _h;

    // Функция BeginOverlay2D: выполняет значимую функцию компонента.
    public void BeginOverlay2D(int width, int height, Vector4? clearColor = null)
    {
        _inOverlay2D = true;
        Flush();

        if (clearColor.HasValue)
        {
            GL.ClearColor(clearColor.Value.X, clearColor.Value.Y, clearColor.Value.Z, clearColor.Value.W);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        }
        else
        {
            GL.Clear(ClearBufferMask.DepthBufferBit);
        }

        _savedView = _viewMatrix;
        _savedProj = _projMatrix;
        _viewMatrix = Matrix4.Identity;
        _projMatrix = Matrix4.CreateOrthographicOffCenter(0, width, height, 0, -1, 1);
        _vertexCount = 0;
        _currentTexture = -2;
    }

    // Функция EndOverlay2D: выполняет значимую функцию компонента.
    public void EndOverlay2D()
    {
        Flush();
        _inOverlay2D = false;
        _overlayOffsetY = 0f;
        _viewMatrix = _savedView;
        _projMatrix = _savedProj;
        _vertexCount = 0;
        _currentTexture = -2;
    }

    // Функция DrawRect2D: выполняет значимую функцию компонента.
    public void DrawRect2D(float x, float y, float w, float h, Vector4 color)
    {
        EnsureState(0, blend: true, depthWrite: false, lighting: 0f, alphaCutoff: 0f);
        var n = Vector3.UnitZ;
        EmitVertex(new Vector3(x, y, 0), n, 0, 0, color);
        EmitVertex(new Vector3(x + w, y, 0), n, 1, 0, color);
        EmitVertex(new Vector3(x + w, y + h, 0), n, 1, 1, color);
        EmitVertex(new Vector3(x, y, 0), n, 0, 0, color);
        EmitVertex(new Vector3(x + w, y + h, 0), n, 1, 1, color);
        EmitVertex(new Vector3(x, y + h, 0), n, 0, 1, color);
    }

    // Функция DrawQuad2D: выполняет значимую функцию компонента.
    public void DrawQuad2D(float x, float y, float w, float h, int texId, Vector4 color,
        float u0, float v0, float u1, float v1)
    {
        EnsureState(texId, blend: true, depthWrite: false, lighting: 0f, alphaCutoff: 0f);
        var n = Vector3.UnitZ;
        EmitVertex(new Vector3(x, y, 0), n, u0, v0, color);
        EmitVertex(new Vector3(x + w, y, 0), n, u1, v0, color);
        EmitVertex(new Vector3(x + w, y + h, 0), n, u1, v1, color);
        EmitVertex(new Vector3(x, y, 0), n, u0, v0, color);
        EmitVertex(new Vector3(x + w, y + h, 0), n, u1, v1, color);
        EmitVertex(new Vector3(x, y + h, 0), n, u0, v1, color);
    }

    // Функция DrawText2D: выполняет значимую функцию компонента.
    public void DrawText2D(string text, float x, float y, float scale, FontAtlas font, Vector4 color)
    {
        float startX = x;
        foreach (var c in text)
        {
            if (c == '\n')
            {
                x = startX;
                y += font.LineHeight * scale;
                continue;
            }
            if (!font.Chars.TryGetValue(c, out var cm)) continue;

            DrawQuad2D(x + cm.OffsetX * scale, y + cm.OffsetY * scale,
                cm.Width * scale, cm.Height * scale,
                font.TextureId, color, cm.U0, cm.V0, cm.U1, cm.V1);
            x += cm.Advance * scale;
        }
    }

    // Функция MeasureText2D: выполняет значимую функцию компонента.
    public Vector2 MeasureText2D(string text, float scale, FontAtlas font)
    {
        float maxW = 0, curW = 0, h = font.LineHeight * scale;
        foreach (var c in text)
        {
            if (c == '\n') { maxW = MathF.Max(maxW, curW); curW = 0; h += font.LineHeight * scale; continue; }
            if (!font.Chars.TryGetValue(c, out var cm)) continue;
            curW += cm.Advance * scale;
        }
        maxW = MathF.Max(maxW, curW);
        return new Vector2(maxW, h);
    }
}
