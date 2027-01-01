using System.Collections.Generic;
using OpenTK.Graphics.OpenGL;
using OpenTK.Mathematics;
using Sharp2D.Core.Graphics.Shaders;
using Sharp2D.Core.Interfaces;
using Sharp2D.Game.Worlds;

namespace Sharp2D.Render
{
    /// <summary>Draws one additive quad per glowing light after the world sprites.</summary>
    internal sealed class LightGlowRenderJob : IRenderJob
    {
        private readonly GenericWorld world;
        private Shader shader;

        public LightGlowRenderJob(GenericWorld world)
        {
            this.world = world;
        }

        private static bool HasGlow(Light light)
        {
            return light.GlowRadius > 0f && light.GlowStrength > 0f && light.Intensity > 0f;
        }

        private static Shader CreateShader()
        {
            var program = new Shader("Sharp2D.Resources.sprite_light.vert",
                "Sharp2D.Resources.light_glow.frag");
            program.LoadAll();
            program.CompileAll();
            try
            {
                program.LinkAll();
                return program;
            }
            catch
            {
                if (program.ProgramID != 0)
                    GL.DeleteProgram(program.ProgramID);
                throw;
            }
            finally
            {
                foreach (var source in program.Sources)
                    GL.DeleteShader(source.ID);
            }
        }

        public void PerformJob()
        {
            lock (GenericRenderJob.RenderLock)
            {
                if (!world.lights.Exists(HasGlow) && !world.dynamicLights.Exists(HasGlow))
                    return;

                shader ??= CreateShader();
                GenericRenderJob.CheckVBO();
                shader.Use();
                var uniforms = shader.Uniforms;
                var camera = Screen.Camera;
                var aspect = Screen.Settings.WindowAspectRatio;
                uniforms.SetUniform(new Vector3(camera.X, camera.Y, 1f / camera.Z), uniforms["camPosAndScale"]);
                uniforms.SetUniform(aspect.X / aspect.Y, uniforms["screenRatioFix"]);
                uniforms.SetUniform(1f, uniforms["spriteScale"]);
                uniforms.SetUniform(0f, uniforms["spriteDepth"]);

                GL.Enable(EnableCap.Blend);
                GL.DepthMask(false);
                GL.BlendFunc(BlendingFactor.One, BlendingFactor.One);
                try
                {
                    DrawLights(world.lights);
                    DrawLights(world.dynamicLights);
                }
                finally
                {
                    // Restore the state left by DrawAlpha.PostDraw.
                    GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
                    GL.DepthMask(true);
                }
            }
        }

        private void DrawLights(List<Light> lights)
        {
            var uniforms = shader.Uniforms;
            foreach (var light in lights)
            {
                if (!HasGlow(light))
                    continue;

                float size = 2f * light.GlowRadius;
                uniforms.SetUniform(new Vector4(light.X, -light.Y, size, size), uniforms["spritePos"]);
                // ShaderColor already contains Intensity.
                uniforms.SetUniform(light.ShaderColor * light.GlowStrength, uniforms["glowColor"]);
                GL.DrawElements(PrimitiveType.Triangles, 6, DrawElementsType.UnsignedInt, 0);
            }
        }

        public void Dispose()
        {
            if (shader == null)
                return;

            int id = shader.ProgramID;
            shader = null;
            Screen.Invoke(() => GL.DeleteProgram(id));
        }
    }
}
