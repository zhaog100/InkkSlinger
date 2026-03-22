using System;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ImageSource
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ImageSource>();

    private ImageSource(Texture2D? texture, int pixelWidth, int pixelHeight, string? uri)
    {
        Log.Debug("[ImageSource] Constructing ImageSource with texture={Texture}, pixelWidth={PixelWidth}, pixelHeight={PixelHeight}, uri={Uri}",
            texture, pixelWidth, pixelHeight, uri);
        Texture = texture;
        PixelWidth = pixelWidth;
        PixelHeight = pixelHeight;
        Uri = uri;
        Log.Debug("[ImageSource] ImageSource constructed successfully");
    }

    public static Func<string, ImageSource?>? UriSourceResolver { get; set; }

    public Texture2D? Texture { get; }

    public int PixelWidth { get; }

    public int PixelHeight { get; }

    public string? Uri { get; }

    public bool HasPixelSize => PixelWidth > 0 && PixelHeight > 0;

    public static ImageSource FromTexture(Texture2D texture)
    {
        Log.Debug("[ImageSource] FromTexture called with texture={Texture}", texture);
        try
        {
            ArgumentNullException.ThrowIfNull(texture);
            Log.Debug("[ImageSource] FromTexture texture validation passed, width={Width}, height={Height}", texture.Width, texture.Height);
            var result = new ImageSource(texture, texture.Width, texture.Height, null);
            Log.Information("[ImageSource] FromTexture created ImageSource from texture successfully");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ImageSource] FromTexture failed");
            throw;
        }
    }

    public static ImageSource FromPixels(int pixelWidth, int pixelHeight)
    {
        Log.Debug("[ImageSource] FromPixels called with pixelWidth={PixelWidth}, pixelHeight={PixelHeight}", pixelWidth, pixelHeight);
        try
        {
            if (pixelWidth <= 0)
            {
                Log.Warning("[ImageSource] FromPixels pixelWidth out of range: {PixelWidth}", pixelWidth);
                throw new ArgumentOutOfRangeException(nameof(pixelWidth), "Pixel width must be positive.");
            }

            if (pixelHeight <= 0)
            {
                Log.Warning("[ImageSource] FromPixels pixelHeight out of range: {PixelHeight}", pixelHeight);
                throw new ArgumentOutOfRangeException(nameof(pixelHeight), "Pixel height must be positive.");
            }

            var result = new ImageSource(null, pixelWidth, pixelHeight, null);
            Log.Information("[ImageSource] FromPixels created ImageSource from pixels successfully: width={PixelWidth}, height={PixelHeight}", pixelWidth, pixelHeight);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ImageSource] FromPixels failed");
            throw;
        }
    }

    public static ImageSource FromUri(string uri)
    {
        Log.Debug("[ImageSource] FromUri called with uri={Uri}", uri);
        try
        {
            if (string.IsNullOrWhiteSpace(uri))
            {
                Log.Warning("[ImageSource] FromUri received empty or whitespace uri");
                throw new ArgumentException("Image URI cannot be empty.", nameof(uri));
            }

            var trimmedUri = uri.Trim();
            Log.Debug("[ImageSource] FromUri validated, trimmed uri={TrimmedUri}", trimmedUri);
            var result = new ImageSource(null, 0, 0, trimmedUri);
            Log.Information("[ImageSource] FromUri created ImageSource from uri successfully");
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ImageSource] FromUri failed");
            throw;
        }
    }

    public ImageSource? Resolve()
    {
        Log.Debug("[ImageSource] Resolve called, HasPixelSize={HasPixelSize}, Uri={Uri}", HasPixelSize, Uri);
        try
        {
            if (HasPixelSize || string.IsNullOrWhiteSpace(Uri))
            {
                Log.Debug("[ImageSource] Resolve early return: HasPixelSize={HasPixelSize}, UriIsNullOrWhiteSpace={UriIsNullOrWhiteSpace}",
                    HasPixelSize, string.IsNullOrWhiteSpace(Uri));
                Log.Information("[ImageSource] Resolve returning this (already resolved or no uri)");
                return this;
            }

            Log.Debug("[ImageSource] Resolve invoking UriSourceResolver for uri={Uri}", Uri);
            var result = UriSourceResolver?.Invoke(Uri);
            Log.Information("[ImageSource] Resolve returned result={Result}", result != null);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ImageSource] Resolve failed");
            return null;
        }
    }
}
