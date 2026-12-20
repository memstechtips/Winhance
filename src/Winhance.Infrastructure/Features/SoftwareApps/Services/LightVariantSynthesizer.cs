using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

// Mono-light source (white-ish marks): only .light.png - the primary already renders in dark mode. Mono-dark
// source (dark-grey marks like Xbox Game Bar): both .light.png AND .dark.png - the primary's #333 tone reads as
// faded against either card. Mid-grey or coloured: nothing.
internal static class LightVariantSynthesizer
{
    // Recolor targets matching Win11 Settings->Apps unplated variants; wipe IconCache if tuned.
    private static readonly (byte R, byte G, byte B) LightVariantTargetColor = (0x1F, 0x1F, 0x1F);
    private static readonly (byte R, byte G, byte B) DarkVariantTargetColor = (0xFF, 0xFF, 0xFF);

    private const byte AlphaDetectionThreshold = 32;

    // Per-pixel saturation prevents vivid small accents (e.g. Sticky Notes) from reading as monochrome via mean saturation.
    private const double MonochromeMinLightness = 0.85;
    private const double MonochromeMaxLightness = 0.40;
    private const double ColoredPixelSaturationThreshold = 0.20;
    private const double ColoredPixelMaxFraction = 0.05;

    // Skip flattening near-solid two-tone containers (e.g. Terminal window + >_ glyph) while still flattening shaded floating objects (Xbox Game Bar).
    private const double TwoToneDarkLightness = 0.30;
    private const double TwoToneLightLightness = 0.70;
    private const double TwoToneMinBandFraction = 0.10;
    private const double TwoToneMaxTransparentFraction = 0.05;

    // Exceptions propagate on purpose: the caller wraps the call with a warning log, so a synthesizer failure (a WinRT
    // error on the second encode, say) is debuggable rather than silently dropping both variants.
    public static async Task<(byte[]? LightVariant, byte[]? DarkVariant)> TryGenerateAsync(
        byte[] primaryBytes,
        CancellationToken ct)
    {
        if (primaryBytes is null || primaryBytes.Length == 0)
            return (null, null);

        // Decode once. Read pixels into a managed byte[] so each variant can
        // operate on its own private copy — no shared SoftwareBitmap, no
        // shared pixel buffer, no cross-encode lifecycle questions.
        int width;
        int height;
        byte[] sourcePixels;
        {
            using var inStream = new InMemoryRandomAccessStream();
            await inStream.WriteAsync(primaryBytes.AsBuffer());
            inStream.Seek(0);

            var decoder = await BitmapDecoder.CreateAsync(inStream);
            var sw = await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight);

            width = (int)sw.PixelWidth;
            height = (int)sw.PixelHeight;
            if (width <= 0 || height <= 0) return (null, null);

            var buffer = new Windows.Storage.Streams.Buffer((uint)(width * height * 4));
            sw.CopyToBuffer(buffer);
            sourcePixels = buffer.ToArray();
        }

        var classification = Classify(sourcePixels);
        if (classification == MonochromeClass.NotMonochrome)
            return (null, null);

        // Light-mode variant: any monochrome icon gets a uniform dark recolor
        // for the light card. (Mono-light primary needs this; mono-dark primary
        // needs it too because its source tone reads as faded against light.)
        var lightVariant = await EncodeRecoloredAsync(
            sourcePixels, width, height, LightVariantTargetColor, ct).ConfigureAwait(false);

        // Dark-mode variant: only mono-dark sources need this. Mono-light
        // primary (e.g. plain white) renders correctly against the dark card
        // unchanged, so we skip the extra cache file.
        byte[]? darkVariant = null;
        if (classification == MonochromeClass.MonochromeDark)
        {
            darkVariant = await EncodeRecoloredAsync(
                sourcePixels, width, height, DarkVariantTargetColor, ct).ConfigureAwait(false);
        }

        return (lightVariant, darkVariant);
    }

    private enum MonochromeClass { NotMonochrome, MonochromeLight, MonochromeDark }

    private static MonochromeClass Classify(byte[] pixels)
    {
        double sumLightness = 0;
        int opaqueCount = 0;
        int coloredCount = 0;
        int darkBandCount = 0;
        int lightBandCount = 0;
        int transparentCount = 0;
        int totalPixels = pixels.Length / 4;

        for (int i = 0; i < pixels.Length; i += 4)
        {
            byte alpha = pixels[i + 3];
            if (alpha <= AlphaDetectionThreshold)
            {
                transparentCount++;
                continue;
            }

            byte b = pixels[i + 0];
            byte g = pixels[i + 1];
            byte r = pixels[i + 2];
            var (l, s) = RgbToLightnessSaturation(r, g, b);
            sumLightness += l;
            opaqueCount++;

            if (s > ColoredPixelSaturationThreshold)
                coloredCount++;

            if (l < TwoToneDarkLightness) darkBandCount++;
            else if (l > TwoToneLightLightness) lightBandCount++;
        }

        if (opaqueCount == 0) return MonochromeClass.NotMonochrome;

        // Bail if any meaningful fraction of the icon carries real color.
        // This is the Sticky-Notes guard: the yellow shape is a minority of
        // total pixels (so mean saturation is low) but still represents real
        // visual content that must not be recolored to grey.
        if (coloredCount > opaqueCount * ColoredPixelMaxFraction)
            return MonochromeClass.NotMonochrome;

        // Skip composed two-tone containers (both dark/light bands on near-solid opaque canvas).
        double transparentFraction = totalPixels > 0
            ? (double)transparentCount / totalPixels
            : 0;
        if (darkBandCount > opaqueCount * TwoToneMinBandFraction
            && lightBandCount > opaqueCount * TwoToneMinBandFraction
            && transparentFraction < TwoToneMaxTransparentFraction)
            return MonochromeClass.NotMonochrome;

        double meanLightness = sumLightness / opaqueCount;

        if (meanLightness > MonochromeMinLightness)
            return MonochromeClass.MonochromeLight;

        if (meanLightness < MonochromeMaxLightness)
            return MonochromeClass.MonochromeDark;

        // Mid-grey (0.40 ≤ L ≤ 0.85): readable against either background,
        // no synthesized variant adds value.
        return MonochromeClass.NotMonochrome;
    }

    // Each variant gets its own pixel buffer and SoftwareBitmap: reusing one SoftwareBitmap after the first encoder
    // flush silently failed for some inputs (mono-dark Xbox Game Bar at 111x114 threw inside WinRT).
    private static async Task<byte[]> EncodeRecoloredAsync(
        byte[] sourcePixels,
        int width,
        int height,
        (byte R, byte G, byte B) target,
        CancellationToken ct)
    {
        var pixels = new byte[sourcePixels.Length];
        Array.Copy(sourcePixels, pixels, sourcePixels.Length);
        RecolorOpaquePixels(pixels, target);

        using var sw = new SoftwareBitmap(
            BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Straight);
        sw.CopyFromBuffer(pixels.AsBuffer());

        using var outStream = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, outStream);
        encoder.SetSoftwareBitmap(sw);
        await encoder.FlushAsync();

        outStream.Seek(0);
        using var managed = outStream.AsStreamForRead();
        using var collector = new MemoryStream();
        await managed.CopyToAsync(collector, ct).ConfigureAwait(false);
        return collector.ToArray();
    }

    private static void RecolorOpaquePixels(byte[] pixels, (byte R, byte G, byte B) target)
    {
        for (int i = 0; i < pixels.Length; i += 4)
        {
            // alpha > 0 (not the detection threshold): recolor antialiasing
            // halo too, otherwise the dark silhouette ends up rimmed by a
            // faint white glow in light mode.
            if (pixels[i + 3] == 0) continue;

            pixels[i + 0] = target.B;
            pixels[i + 1] = target.G;
            pixels[i + 2] = target.R;
        }
    }

    private static (double L, double S) RgbToLightnessSaturation(byte rByte, byte gByte, byte bByte)
    {
        double r = rByte / 255.0;
        double g = gByte / 255.0;
        double b = bByte / 255.0;

        double max = Math.Max(r, Math.Max(g, b));
        double min = Math.Min(r, Math.Min(g, b));
        double l = (max + min) / 2.0;

        double s;
        if (max == min)
        {
            s = 0;
        }
        else
        {
            double d = max - min;
            s = l > 0.5 ? d / (2.0 - max - min) : d / (max + min);
        }

        return (l, s);
    }
}
