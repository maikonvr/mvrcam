namespace MVRCam.Infrastructure;

/// <summary>
/// Logica pura de zoom digital centralizado para o LibVLC.
/// Converte um fator de zoom em uma string CropGeometry ("WxH+X+Y") que recorta
/// a regiao central do video; o autofit do player amplia esse recorte ate preencher o tile.
/// Sem dependencia do LibVLC nativo: 100% testavel.
/// </summary>
public static class VlcZoom
{
    public const double MinZoom = 1.0;
    public const double MaxZoom = 4.0;
    public const double ZoomStep = 0.25;

    /// <summary>Limita o fator ao intervalo [MinZoom, MaxZoom].</summary>
    public static double Clamp(double factor)
    {
        if (double.IsNaN(factor) || factor < MinZoom) return MinZoom;
        if (factor > MaxZoom) return MaxZoom;
        return factor;
    }

    /// <summary>Proximo passo de zoom (aproxima), limitado a MaxZoom.</summary>
    public static double StepIn(double factor) => Clamp(factor + ZoomStep);

    /// <summary>Passo de zoom anterior (afasta), limitado a MinZoom.</summary>
    public static double StepOut(double factor) => Clamp(factor - ZoomStep);

    /// <summary>
    /// CropGeometry para recortar a regiao central correspondente ao fator.
    /// Retorna string vazia quando nao ha zoom (fator menor ou igual a MinZoom) ou dimensoes invalidas.
    /// </summary>
    public static string CropGeometry(uint width, uint height, double factor)
    {
        var f = Clamp(factor);
        if (f <= MinZoom || width == 0 || height == 0) return string.Empty;

        var cropW = (uint)Math.Round(width / f);
        var cropH = (uint)Math.Round(height / f);
        if (cropW == 0 || cropH == 0) return string.Empty;

        var x = (width - cropW) / 2;
        var y = (height - cropH) / 2;
        return $"{cropW}x{cropH}+{x}+{y}";
    }
}
