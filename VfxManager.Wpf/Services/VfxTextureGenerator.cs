using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using VfxManager.Core.Models;

namespace VfxManager.Wpf.Services;

/// <summary>
/// Контракт генератора процедурных VFX-текстур (масок частиц с альфа-каналом) для Unity и Unreal Engine 5.
/// </summary>
public interface IVfxTextureGenerator
{
    /// <summary>
    /// Генерирует 32-битное растровое изображение (BGRA) маски спецэффекта заданного размера.
    /// </summary>
    /// <param name="style">Стиль генерируемой маски.</param>
    /// <param name="hexColor">Основной цвет в формате #RRGGBB.</param>
    /// <param name="shaderComplexity">Детализация/сложность рисунка (1–5).</param>
    /// <param name="overdrawLayers">Плотность свечения/слоёв.</param>
    /// <param name="size">Размер квадратной текстуры в пикселях (например, 256 или 512).</param>
    /// <returns>Готовый <see cref="BitmapSource"/> с альфа-каналом.</returns>
    BitmapSource GenerateTexture(VfxStyle style, string hexColor, int shaderComplexity, int overdrawLayers, int size = 256);

    /// <summary>
    /// Сохраняет сгенерированную VFX-текстуру в формате PNG с прозрачностью на диск.
    /// </summary>
    /// <param name="texture">Изображение текстуры.</param>
    /// <param name="filePath">Путь сохранения файла .png.</param>
    void SaveAsPng(BitmapSource texture, string filePath);
}

/// <summary>
/// Генератор процедурных альфа-текстур VFX (Glow, Голограмма, Спираль портала, Дым/Туман, Глитч) для Unity и UE5.
/// </summary>
public class VfxTextureGenerator : IVfxTextureGenerator
{
    /// <inheritdoc />
    public BitmapSource GenerateTexture(VfxStyle style, string hexColor, int shaderComplexity, int overdrawLayers, int size = 256)
    {
        size = Math.Clamp(size, 64, 1024);
        Color baseColor = ParseHexOrDefault(hexColor);

        int stride = size * 4;
        byte[] pixels = new byte[size * stride];
        double invHalf = 2.0 / size;
        int complexity = Math.Clamp(shaderComplexity, 1, 5);
        double softness = Math.Clamp(1.0 + overdrawLayers * 0.15, 1.0, 2.5);

        for (int y = 0; y < size; y++)
        {
            double ny = (y + 0.5) * invHalf - 1.0;
            int rowOffset = y * stride;

            for (int x = 0; x < size; x++)
            {
                double nx = (x + 0.5) * invHalf - 1.0;
                double r = Math.Sqrt(nx * nx + ny * ny);
                double angle = Math.Atan2(ny, nx);

                double intensity;
                double coreWhite = 0.0;
                Color pixelColor = baseColor;

                switch (style)
                {
                    case VfxStyle.Hologram:
                    {
                        double ringFreq = 4.0 + complexity * 2.0;
                        double rings = Math.Pow(Math.Max(0, Math.Cos((r * ringFreq - 0.3) * Math.PI)), 6.0);
                        double outerRim = Math.Exp(-Math.Pow((r - 0.78) * 14.0, 2.0));
                        double ticks = r > 0.62 && r < 0.88 ? Math.Pow(Math.Max(0, Math.Cos(angle * (8 + complexity * 4))), 8.0) : 0.0;
                        double scanline = 0.72 + 0.28 * Math.Sin(y * 0.45);
                        double mask = SmoothStep(1.0, 0.86, r);
                        intensity = Math.Clamp((rings * 0.55 + outerRim * 0.95 + ticks * 0.6) * scanline * mask, 0, 1);
                        coreWhite = outerRim * 0.55;
                        break;
                    }

                    case VfxStyle.Portal:
                    {
                        double arms = 2 + complexity;
                        double twist = r * (6.0 + complexity * 1.4);
                        double spiral = 0.5 + 0.5 * Math.Sin(angle * arms + twist);
                        double ring = Math.Exp(-Math.Pow((r - 0.52) * 3.8, 2.0));
                        double edgeFade = SmoothStep(1.0, 0.25, r);
                        intensity = Math.Clamp(ring * (0.35 + 0.85 * Math.Pow(spiral, 1.6)) * edgeFade, 0, 1);
                        coreWhite = Math.Pow(ring * spiral, 3.0) * 0.7;
                        break;
                    }

                    case VfxStyle.Volumetric:
                    {
                        double n1 = FractalNoise(nx * (2.2 + complexity * 0.45) + 4.1, ny * (2.2 + complexity * 0.45) + 7.3);
                        double radial = Math.Pow(Math.Max(0, 1.0 - r), 1.35 / softness);
                        intensity = Math.Clamp(radial * (0.45 + 0.85 * n1), 0, 1);
                        coreWhite = Math.Pow(intensity, 2.5) * 0.35;
                        break;
                    }

                    case VfxStyle.Glitch:
                    {
                        int band = y / Math.Max(4, 18 - complexity * 2);
                        double bandHash = Hash2D(band, 13);
                        double shift = (bandHash - 0.5) * 0.35;
                        double block = Hash2D((int)((nx + shift) * (6 + complexity * 2)), band);
                        double radialMask = SmoothStep(1.0, 0.45, Math.Abs(nx)) * SmoothStep(1.0, 0.45, Math.Abs(ny));
                        intensity = block > (0.55 - complexity * 0.05) ? radialMask * (0.45 + 0.55 * bandHash) : radialMask * 0.08;
                        if (bandHash > 0.65)
                        {
                            pixelColor = Color.FromRgb(0, 238, 255);
                        }
                        coreWhite = intensity > 0.8 ? 0.4 : 0.0;
                        break;
                    }

                    default: // Sparks / Starburst Radial Glow
                    {
                        double glow = Math.Pow(Math.Max(0, 1.0 - r), 2.1 / softness);
                        int rayCount = 4 + complexity * 2;
                        double rays = Math.Pow(Math.Abs(Math.Cos(angle * rayCount * 0.5)), 10.0) * Math.Max(0, 1.0 - r * 0.95);
                        double hotCore = Math.Exp(-r * r * 18.0);
                        intensity = Math.Clamp(glow * 0.75 + rays * 0.65 + hotCore, 0, 1);
                        coreWhite = Math.Clamp(hotCore * 0.95 + rays * 0.35, 0, 1);
                        break;
                    }
                }

                byte a = (byte)Math.Clamp(intensity * 255.0, 0, 255);
                byte rr = (byte)Math.Clamp(pixelColor.R + (255 - pixelColor.R) * coreWhite, 0, 255);
                byte gg = (byte)Math.Clamp(pixelColor.G + (255 - pixelColor.G) * coreWhite, 0, 255);
                byte bb = (byte)Math.Clamp(pixelColor.B + (255 - pixelColor.B) * coreWhite, 0, 255);

                int idx = rowOffset + x * 4;
                pixels[idx] = bb;
                pixels[idx + 1] = gg;
                pixels[idx + 2] = rr;
                pixels[idx + 3] = a;
            }
        }

        var wb = new WriteableBitmap(size, size, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, size, size), pixels, stride, 0);
        wb.Freeze();
        return wb;
    }

    /// <inheritdoc />
    public void SaveAsPng(BitmapSource texture, string filePath)
    {
        ArgumentNullException.ThrowIfNull(texture);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(texture));
        using var stream = File.Create(filePath);
        encoder.Save(stream);
    }

    /// <summary>Вычисляет плавный многооктавный шум для текстур дыма и тумана.</summary>
    private static double FractalNoise(double x, double y)
    {
        double sum = 0;
        double amp = 0.55;
        double freq = 1.0;
        for (int i = 0; i < 4; i++)
        {
            sum += ValueNoise(x * freq, y * freq) * amp;
            freq *= 2.05;
            amp *= 0.5;
        }
        return Math.Clamp(sum, 0, 1);
    }

    /// <summary>Вычисляет билинейно интерполированный 2D-шум.</summary>
    private static double ValueNoise(double x, double y)
    {
        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        double fx = x - x0;
        double fy = y - y0;
        double ux = fx * fx * (3 - 2 * fx);
        double uy = fy * fy * (3 - 2 * fy);

        double a = Hash2D(x0, y0);
        double b = Hash2D(x0 + 1, y0);
        double c = Hash2D(x0, y0 + 1);
        double d = Hash2D(x0 + 1, y0 + 1);

        return (a + (b - a) * ux) + ((c - a) + (a - b - c + d) * ux) * uy;
    }

    /// <summary>Детерминированный псевдослучайный хэш для координат сетки.</summary>
    private static double Hash2D(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0x7fffffff) / (double)int.MaxValue;
    }

    /// <summary>Плавная функция перехода Эрмита.</summary>
    private static double SmoothStep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    /// <summary>Безопасно преобразует HEX-цвет в <see cref="Color"/>.</summary>
    private static Color ParseHexOrDefault(string hex)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorConverter.ConvertFromString(hex) is Color c)
            {
                return c;
            }
        }
        catch
        {
            // Возврат цвета по умолчанию
        }

        return Color.FromRgb(184, 255, 0);
    }
}
