// Mobile SpriteBatch events cover calls routed through the converter. Cache each
// composed chain at subscription time so drawing doesn't allocate per sprite.
using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using BunnyLoader.Interop;

namespace Microsoft.Xna.Framework.Graphics
{
    public static class On_SpriteBatch
    {
        public delegate void orig_End(SpriteBatch batch);
        public delegate void hook_End(orig_End orig, SpriteBatch batch);
        private static hook_End hooks0;
        internal static orig_End dispatch0 = DesktopGraphics.EndOriginal;
        public static event hook_End End
        {
            add { hooks0 += value; Refresh0(); }
            remove { hooks0 -= value; Refresh0(); }
        }
        private static void Refresh0()
        {
            orig_End chain = DesktopGraphics.EndOriginal;
            if (hooks0 != null)
                foreach (hook_End hook in hooks0.GetInvocationList()) {
                    var next = chain;
                    chain = (batch) => hook(next, batch);
                }
            dispatch0 = chain;
        }

        public delegate void orig_Begin_SpriteSortMode_bool(SpriteBatch batch, SpriteSortMode sort, bool deferred);
        public delegate void hook_Begin_SpriteSortMode_bool(orig_Begin_SpriteSortMode_bool orig, SpriteBatch batch, SpriteSortMode sort, bool deferred);
        private static hook_Begin_SpriteSortMode_bool hooks1;
        internal static orig_Begin_SpriteSortMode_bool dispatch1 = DesktopGraphics.BeginOriginal;
        public static event hook_Begin_SpriteSortMode_bool Begin_SpriteSortMode_bool
        {
            add { hooks1 += value; Refresh1(); }
            remove { hooks1 -= value; Refresh1(); }
        }
        private static void Refresh1()
        {
            orig_Begin_SpriteSortMode_bool chain = DesktopGraphics.BeginOriginal;
            if (hooks1 != null)
                foreach (hook_Begin_SpriteSortMode_bool hook in hooks1.GetInvocationList()) {
                    var next = chain;
                    chain = (batch, sort, deferred) => hook(next, batch, sort, deferred);
                }
            dispatch1 = chain;
        }

        public delegate void orig_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool(SpriteBatch batch, SpriteSortMode sort, BlendState blend, SamplerState sampler,
            DepthStencilState depth, RasterizerState raster, Effect effect, Matrix? transform, bool deferred);
        public delegate void hook_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool(orig_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool orig, SpriteBatch batch, SpriteSortMode sort, BlendState blend, SamplerState sampler,
            DepthStencilState depth, RasterizerState raster, Effect effect, Matrix? transform, bool deferred);
        private static hook_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool hooks2;
        internal static orig_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool dispatch2 = DesktopGraphics.BeginOriginal;
        public static event hook_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool
        {
            add { hooks2 += value; Refresh2(); }
            remove { hooks2 -= value; Refresh2(); }
        }
        private static void Refresh2()
        {
            orig_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool chain = DesktopGraphics.BeginOriginal;
            if (hooks2 != null)
                foreach (hook_Begin_SpriteSortMode_BlendState_SamplerState_DepthStencilState_RasterizerState_Effect_Nullable_bool hook in hooks2.GetInvocationList()) {
                    var next = chain;
                    chain = (batch, sort, blend, sampler, depth, raster, effect, transform, deferred) => hook(next, batch, sort, blend, sampler, depth, raster, effect, transform, deferred);
                }
            dispatch2 = chain;
        }
    }
}

namespace BunnyLoader.Interop
{
    public static partial class DesktopGraphics
    {
        internal static void InvokeEnd(SpriteBatch batch) =>
            On_SpriteBatch.dispatch0(batch);
        internal static void InvokeBegin(SpriteBatch batch, SpriteSortMode sort, bool deferred) =>
            On_SpriteBatch.dispatch1(batch, sort, deferred);
        internal static void InvokeBegin(SpriteBatch batch, SpriteSortMode sort, BlendState blend, SamplerState sampler,
            DepthStencilState depth, RasterizerState raster, Effect effect, Matrix? transform, bool deferred) =>
            On_SpriteBatch.dispatch2(batch, sort, blend, sampler, depth, raster, effect, transform, deferred);
    }
}
