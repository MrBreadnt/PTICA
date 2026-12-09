namespace PTICA.Rendering;

// Класс DrawCommand: команда отрисовки одного объекта.
public struct DrawCommand
{
    public const int CmdCube = 0;
    public const int CmdSprite = 1;
    public const int CmdGround = 2;
    public const int CmdModel = 3;
    public const int CmdBillboard = 4;

    public int Type;
    public int TexId;
    public int ModelId;
    public float X, Y, Z;
    public float Size;
    public float Aspect;
    public float Rx, Ry, Rz;
    public float R, G, B, A;


    public float SizeX, SizeY, SizeZ;
}
