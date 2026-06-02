namespace MVRCam.Models;

public enum GridLayout
{
    Single = 1,
    Grid2x2 = 2,
    Grid3x3 = 3,
    Grid4x4 = 4
}

public static class GridLayoutExtensions
{
    /// <summary>Numero de linhas/colunas do UniformGrid e capacidade total.</summary>
    public static int Dimension(this GridLayout layout) => (int)layout;
    public static int Capacity(this GridLayout layout) => (int)layout * (int)layout;
}
