using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal interface IRenderSurfaceManagedBackend
{
    IRenderSurfaceManagedSession Create(GraphicsDevice graphicsDevice, int pixelWidth, int pixelHeight);
}

internal interface IRenderSurfaceManagedSession : IDisposable
{
    GraphicsDevice GraphicsDevice { get; }

    int PixelWidth { get; }

    int PixelHeight { get; }

    bool IsDisposed { get; }

    ImageSource Surface { get; }

    void Render(SpriteBatch? uiSpriteBatch, Color clearColor, Action<SpriteBatch, Rectangle> drawCallback);
}

internal sealed class DefaultRenderSurfaceManagedBackend : IRenderSurfaceManagedBackend
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DefaultRenderSurfaceManagedBackend>();

    private static readonly RasterizerState OffscreenRasterizerState = new()
    {
        CullMode = CullMode.None,
        ScissorTestEnable = true
    };

    public IRenderSurfaceManagedSession Create(GraphicsDevice graphicsDevice, int pixelWidth, int pixelHeight)
    {
        Log.Debug("[RenderSurfaceManagedBackend] Create called with pixelWidth={PixelWidth}, pixelHeight={PixelHeight}", pixelWidth, pixelHeight);
        var session = new DefaultRenderSurfaceManagedSession(graphicsDevice, pixelWidth, pixelHeight);
        Log.Information("[RenderSurfaceManagedBackend] Created managed session for graphicsDevice={GraphicsDeviceHash}, pixelWidth={PixelWidth}, pixelHeight={PixelHeight}",
            graphicsDevice.GetHashCode(), pixelWidth, pixelHeight);
        return session;
    }

    private sealed class DefaultRenderSurfaceManagedSession : IRenderSurfaceManagedSession
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DefaultRenderSurfaceManagedSession));

        private readonly RenderTarget2D _renderTarget;
        private readonly SpriteBatch _spriteBatch;

        public DefaultRenderSurfaceManagedSession(GraphicsDevice graphicsDevice, int pixelWidth, int pixelHeight)
        {
            Log.Debug("[RenderSurfaceManagedBackend] DefaultRenderSurfaceManagedSession constructor entered with graphicsDevice={GraphicsDeviceHash}, pixelWidth={PixelWidth}, pixelHeight={PixelHeight}",
                graphicsDevice?.GetHashCode(), pixelWidth, pixelHeight);

            if (graphicsDevice == null)
            {
                Log.Error("[RenderSurfaceManagedBackend] GraphicsDevice is null in DefaultRenderSurfaceManagedSession constructor");
                throw new ArgumentNullException(nameof(graphicsDevice));
            }

            if (pixelWidth <= 0)
            {
                Log.Error("[RenderSurfaceManagedBackend] pixelWidth is out of range: {PixelWidth}", pixelWidth);
                throw new ArgumentOutOfRangeException(nameof(pixelWidth));
            }

            if (pixelHeight <= 0)
            {
                Log.Error("[RenderSurfaceManagedBackend] pixelHeight is out of range: {PixelHeight}", pixelHeight);
                throw new ArgumentOutOfRangeException(nameof(pixelHeight));
            }

            GraphicsDevice = graphicsDevice;
            PixelWidth = pixelWidth;
            PixelHeight = pixelHeight;

            Log.Debug("[RenderSurfaceManagedBackend] Creating RenderTarget2D with pixelWidth={PixelWidth}, pixelHeight={PixelHeight}", pixelWidth, pixelHeight);
            _renderTarget = new RenderTarget2D(
                graphicsDevice,
                pixelWidth,
                pixelHeight,
                mipMap: false,
                preferredFormat: SurfaceFormat.Color,
                preferredDepthFormat: DepthFormat.None);
            Log.Debug("[RenderSurfaceManagedBackend] RenderTarget2D created with hash={RenderTargetHash}", _renderTarget.GetHashCode());

            Log.Debug("[RenderSurfaceManagedBackend] Creating SpriteBatch for graphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
            _spriteBatch = new SpriteBatch(graphicsDevice);
            Log.Debug("[RenderSurfaceManagedBackend] SpriteBatch created with hash={SpriteBatchHash}", _spriteBatch.GetHashCode());

            Surface = ImageSource.FromTexture(_renderTarget);
            Log.Information("[RenderSurfaceManagedBackend] DefaultRenderSurfaceManagedSession fully constructed with PixelWidth={PixelWidth}, PixelHeight={PixelHeight}, Surface={SurfaceHash}",
                PixelWidth, PixelHeight, Surface?.GetHashCode());
        }

        public GraphicsDevice GraphicsDevice { get; }

        public int PixelWidth { get; }

        public int PixelHeight { get; }

        public bool IsDisposed { get; private set; }

        public ImageSource Surface { get; }

        public void Render(SpriteBatch? uiSpriteBatch, Color clearColor, Action<SpriteBatch, Rectangle> drawCallback)
        {
            Log.Debug("[RenderSurfaceManagedBackend] Render called with uiSpriteBatch={UiSpriteBatchHash}, clearColor={ClearColor}, drawCallback={DrawCallbackPresent}",
                uiSpriteBatch?.GetHashCode(), clearColor, drawCallback != null);

            try
            {
                ArgumentNullException.ThrowIfNull(uiSpriteBatch);
            }
            catch (ArgumentNullException ex)
            {
                Log.Error(ex, "[RenderSurfaceManagedBackend] uiSpriteBatch is null in Render");
                throw;
            }

            try
            {
                ArgumentNullException.ThrowIfNull(drawCallback);
            }
            catch (ArgumentNullException ex)
            {
                Log.Error(ex, "[RenderSurfaceManagedBackend] drawCallback is null in Render");
                throw;
            }

            if (IsDisposed)
            {
                Log.Error("[RenderSurfaceManagedBackend] Render called on disposed DefaultRenderSurfaceManagedSession");
                throw new ObjectDisposedException(nameof(DefaultRenderSurfaceManagedSession));
            }

            if (!ReferenceEquals(uiSpriteBatch.GraphicsDevice, GraphicsDevice))
            {
                Log.Error("[RenderSurfaceManagedBackend] GraphicsDevice mismatch - UI SpriteBatch uses different device. UI SpriteBatch Device={UiDeviceHash}, Session Device={SessionDeviceHash}",
                    uiSpriteBatch.GraphicsDevice.GetHashCode(), GraphicsDevice.GetHashCode());
                throw new InvalidOperationException("The UI SpriteBatch uses a different GraphicsDevice than the managed surface session.");
            }

            Log.Debug("[RenderSurfaceManagedBackend] Suspending active batch for render target switch");
            var suspendedState = UiDrawing.SuspendActiveBatch(uiSpriteBatch);
            Log.Debug("[RenderSurfaceManagedBackend] Active batch suspended, state captured");

            try
            {
                Log.Debug("[RenderSurfaceManagedBackend] Setting render target to _renderTarget hash={RenderTargetHash}", _renderTarget.GetHashCode());
                GraphicsDevice.SetRenderTarget(_renderTarget);

                Log.Debug("[RenderSurfaceManagedBackend] Resetting graphics device state");
                UiDrawing.ResetState(GraphicsDevice);

                Log.Debug("[RenderSurfaceManagedBackend] Clearing graphics device with clearColor={ClearColor}", clearColor);
                GraphicsDevice.Clear(clearColor);

                Log.Debug("[RenderSurfaceManagedBackend] Beginning sprite batch with SpriteSortMode=Deferred, BlendState=AlphaBlend, SamplerState=LinearClamp, DepthStencilState=None, RasterizerState=OffscreenRasterizerState");
                _spriteBatch.Begin(
                    sortMode: SpriteSortMode.Deferred,
                    blendState: BlendState.AlphaBlend,
                    samplerState: SamplerState.LinearClamp,
                    depthStencilState: DepthStencilState.None,
                    rasterizerState: OffscreenRasterizerState);

                Log.Debug("[RenderSurfaceManagedBackend] Setting active batch state for GraphicsDevice={GraphicsDeviceHash}", GraphicsDevice.GetHashCode());
                UiDrawing.SetActiveBatchState(
                    GraphicsDevice,
                    SpriteSortMode.Deferred,
                    BlendState.AlphaBlend,
                    SamplerState.LinearClamp,
                    DepthStencilState.None,
                    OffscreenRasterizerState);

                try
                {
                    Log.Debug("[RenderSurfaceManagedBackend] Executing drawCallback with SpriteBatch={SpriteBatchHash}, Rectangle(0,0,{PixelWidth},{PixelHeight})",
                        _spriteBatch.GetHashCode(), PixelWidth, PixelHeight);
                    drawCallback(_spriteBatch, new Rectangle(0, 0, PixelWidth, PixelHeight));
                    Log.Debug("[RenderSurfaceManagedBackend] drawCallback completed successfully");
                }
                finally
                {
                    Log.Debug("[RenderSurfaceManagedBackend] Clearing active batch state");
                    UiDrawing.ClearActiveBatchState(GraphicsDevice);

                    Log.Debug("[RenderSurfaceManagedBackend] Ending sprite batch");
                    _spriteBatch.End();
                    Log.Debug("[RenderSurfaceManagedBackend] Sprite batch ended");
                }
            }
            finally
            {
                Log.Debug("[RenderSurfaceManagedBackend] Resuming suspended batch, uiSpriteBatch={UiSpriteBatchHash}", uiSpriteBatch.GetHashCode());
                UiDrawing.ResumeSuspendedBatch(uiSpriteBatch, suspendedState);
                Log.Debug("[RenderSurfaceManagedBackend] Render completed, render target set back to null");
            }

            Log.Information("[RenderSurfaceManagedBackend] Render completed successfully for pixelWidth={PixelWidth}, pixelHeight={PixelHeight}, clearColor={ClearColor}",
                PixelWidth, PixelHeight, clearColor);
        }

        public void Dispose()
        {
            Log.Debug("[RenderSurfaceManagedBackend] Dispose called, current IsDisposed={IsDisposed}", IsDisposed);

            if (IsDisposed)
            {
                Log.Debug("[RenderSurfaceManagedBackend] Dispose early return - already disposed");
                return;
            }

            Log.Debug("[RenderSurfaceManagedBackend] Disposing - setting IsDisposed=true");
            IsDisposed = true;

            Log.Debug("[RenderSurfaceManagedBackend] Disposing SpriteBatch with hash={SpriteBatchHash}", _spriteBatch.GetHashCode());
            _spriteBatch.Dispose();

            Log.Debug("[RenderSurfaceManagedBackend] Disposing RenderTarget2D with hash={RenderTargetHash}", _renderTarget.GetHashCode());
            _renderTarget.Dispose();

            Log.Information("[RenderSurfaceManagedBackend] DefaultRenderSurfaceManagedSession disposed successfully");
        }
    }
}
