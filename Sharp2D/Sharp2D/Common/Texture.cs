using System;
using System.Collections.Generic;
using System.Reflection;
using OpenTK.Graphics.OpenGL;
using GLPixelFormat = OpenTK.Graphics.OpenGL.PixelFormat;
using GLPixelInternalFormat = OpenTK.Graphics.OpenGL.PixelInternalFormat;
using System.IO;
using System.Runtime.CompilerServices;
using Sharp2D.Core.Interfaces;
using SkiaSharp;

namespace Sharp2D
{
    public class Texture : ITextureHolder
    {
        private static Dictionary<string, Texture> cache = new Dictionary<string, Texture>();

        public static Texture NewTexture(string resource)
        {
            if (cache.ContainsKey(resource))
                return cache[resource];

            Texture texture = new Texture();
            texture.Name = resource;

            cache.Add(resource, texture);

            return texture;
        }

        public int ID { get; private set; }

        public int MinFilter { get; set; }

        public int MagFilter { get; set; }

        public int ImageWidth { get; private set; }

        public int ImageHeight { get; private set; }

        public int TextureWidth { get; private set; }

        public int TextureHeight { get; private set; }

        public SKColorType ColorType { get; set; } = SKColorType.Bgra8888;

        public GLPixelFormat PixelFormat
        {
            get
            {
                return ColorType switch
                {
                    SKColorType.Bgra8888 => GLPixelFormat.Bgra,
                    SKColorType.Rgba8888 => GLPixelFormat.Rgba,
                    SKColorType.Gray8 => GLPixelFormat.Red,
                    _ => GLPixelFormat.Rgba
                };
            }
        }

        public GLPixelInternalFormat PixelInternalFormat
        {
            get
            {
                return ColorType switch
                {
                    SKColorType.Gray8 => GLPixelInternalFormat.R8,
                    _ => GLPixelInternalFormat.Rgba
                };
            }
        }

        public bool Loaded
        {
            get
            {
                return Bitmap != null;
            }
        }

        public bool Uploaded
        {
            get
            {
                return ID != -1;
            }
        }

        public bool IsDirty => IsBitmapDirty || IsParametersDirty;
        
        public bool IsBitmapDirty { get; private set; }
        
        public bool IsParametersDirty { get; private set; }

        public bool HasAlpha { get; private set; }

        public string Name { get; private set; }

        private SKBitmap _bitmap;

        public SKBitmap Bitmap
        {
            get
            {
                return _bitmap;
            }
            private set
            {
                if (ReferenceEquals(_bitmap, value))
                    return;
                
                _bitmap?.Dispose();
                _bitmap = value;
                
                // if we set a new bitmap, we need to upload it later
                MarkBitmapDirty();
            }
        }

        private Texture() { ID = -1; MinFilter = (int)TextureMinFilter.Nearest; MagFilter = (int)TextureMagFilter.Nearest; }

        private Dictionary<TextureParameterName, int> texParams = new Dictionary<TextureParameterName, int>();

        public void LoadTextureFromResource()
        {
            Screen.ValidateOpenGLUnsafe("Texture.LoadTextureFromResource", true);
            Assembly extender = Assembly.GetEntryAssembly();
            Assembly sharp2d = this.GetType().Assembly;

            Stream stream = extender.GetManifestResourceStream(Name) ?? sharp2d.GetManifestResourceStream(Name);

            if (stream == null)
                throw new FileNotFoundException("Could not find resource " + Name);

            // Decode stream into SKBitmap
            var temp = SKBitmap.Decode(stream);
            var info = new SKImageInfo(temp.Width, temp.Height, ColorType, SKAlphaType.Premul);
            Bitmap = new SKBitmap(info);
            temp.CopyTo(Bitmap);
            temp.Dispose();
            HasAlpha = Bitmap.ContainsAlpha();
            ValidateSize();
            DefaultTextureParameters();
        }

        public void LoadTextureFromFile()
        {
            Screen.ValidateOpenGLUnsafe("Texture.LoadTextureFromFile", true);

            SKBitmap temp;
            using (var fs = new FileStream(Name, FileMode.Open))
            {
                temp = SKBitmap.Decode(fs);
            }
            
            var info = new SKImageInfo(temp.Width, temp.Height, ColorType, SKAlphaType.Premul);
            Bitmap = new SKBitmap(info);
            temp.CopyTo(Bitmap);
            temp.Dispose();
            HasAlpha = Bitmap.ContainsAlpha();

            ValidateSize();
            DefaultTextureParameters();
        }

        private void ValidateSize()
        {
            ImageWidth = Bitmap.Width;
            ImageHeight = Bitmap.Height;

            TextureWidth = ((ImageWidth & (ImageWidth - 1)) == 0 ? ImageWidth : 2);
            TextureHeight = ((ImageHeight & (ImageHeight - 1)) == 0 ? ImageHeight : 2);

            while (TextureWidth < ImageWidth) TextureWidth *= 2;

            while (TextureHeight < ImageHeight) TextureHeight *= 2;

            if (TextureWidth != ImageWidth || TextureHeight != ImageHeight)
            {
                // Create a new bitmap with the proper power-of-two dimensions.
                SKBitmap newBitmap = new SKBitmap(TextureWidth, TextureHeight, ColorType, SKAlphaType.Premul);
                using (var canvas = new SKCanvas(newBitmap))
                {
                    // Draw the original bitmap into the new one.
                    SKRect destRect = new SKRect(0, 0, ImageWidth, ImageHeight);
                    SKRect srcRect = new SKRect(0, 0, ImageWidth, ImageHeight);
                    canvas.DrawBitmap(Bitmap, srcRect, destRect);
                }

                Bitmap = newBitmap;
            }
        }

        public void UploadOrUpdate()
        {
            Screen.ValidateOpenGLSafe("Texture.CreateOrupdate");

            if (!Loaded)
                throw new InvalidOperationException(
                    $"Texture '{Name}' is not loaded and cannot be uploaded to the GPU");

            if (!Uploaded)
                Upload();
            else if (IsDirty)
                UpdateGpuTexture();
        }

        public void MarkBitmapDirty()
        {
            IsBitmapDirty = true;
        }

        public void ReleaseGpuTexture()
        {
            if (!Uploaded)
                return;
            
            Screen.ValidateOpenGLSafe("Texture.ReleaseGpuTexture");
            
            GL.DeleteTexture(ID);
            
            if (_currentBind == ID)
                _currentBind = -1;
            
            ID = -1;
        }
        
        public void AddTextureParameter<T>(TextureParameterName parameterName, T value) where T : struct, Enum
        {
            // determine correct backing type of enum
            int val = Unsafe.SizeOf<T>() switch
            {
                1 => Unsafe.As<T, byte>(ref value),
                2 => Unsafe.As<T, short>(ref value),
                4 => Unsafe.As<T, int>(ref value),
                8 => (int)Unsafe.As<T, long>(ref value),
                _ => Convert.ToInt32(value)
            };

            AddTextureParameter(parameterName, val);
        }

        public void AddTextureParameter(TextureParameterName parameterName, int value)
        {
            texParams[parameterName] = value;
            IsParametersDirty = true;
        }

        private void DefaultTextureParameters()
        {
            AddTextureParameter(TextureParameterName.TextureMinFilter, MinFilter);
            AddTextureParameter(TextureParameterName.TextureMagFilter, MagFilter);
        }
        
        private void Upload()
        {
            if (Uploaded)
                return;
            
            Screen.ValidateOpenGLSafe("Texture.Upload");

            ID = GL.GenTexture();
            // we'll just mark it as dirty to be safe
            IsBitmapDirty = true;
            IsParametersDirty = true;
            UpdateGpuTexture();
        }

        private void UpdateGpuTexture()
        {
            BindIfNeeded();

            if (IsParametersDirty)
            {
                foreach (var parameter in texParams.Keys)
                {
                    GL.TexParameter(TextureTarget.Texture2D, parameter, texParams[parameter]);
                }

                IsParametersDirty = false;
            }

            if (IsBitmapDirty)
            {
                IntPtr pixelData = Bitmap.GetPixels();
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat, Bitmap.Width, Bitmap.Height, 0,
                    PixelFormat, PixelType.UnsignedByte, pixelData);

                IsBitmapDirty = false;
            }
        }

        private static int _currentBind;
        public void Bind()
        {
            Screen.ValidateOpenGLSafe("Texture.Bind");

            if (!Loaded)
                throw new InvalidOperationException($"Texture '{Name}' has not been loaded");

            UploadOrUpdate();

            BindIfNeeded();
        }

        private void BindIfNeeded()
        {
            if (_currentBind == ID)
                return;
            
            GL.BindTexture(TextureTarget.Texture2D, ID);
            _currentBind = ID;
        }

        public void ClearTexture()
        {
            if (!Loaded)
                throw new InvalidOperationException("Cannot clear a null texture!");

            using (var canvas = new SKCanvas(Bitmap))
            {
                canvas.Clear(SKColors.Transparent);
            }
            
            MarkBitmapDirty();
        }

        public void BlankTexture(int width, int height)
        {
            Bitmap = new SKBitmap(width, height, ColorType, SKAlphaType.Premul);
            ValidateSize();
            DefaultTextureParameters();
            MarkBitmapDirty();
        }

        public Texture Clone()
        {
            var texture = new Texture
            {
                Name = Name,
                Bitmap = Bitmap.Copy(ColorType), // SKBitmap.Copy() creates a duplicate
                MagFilter = MagFilter,
                MinFilter = MinFilter,
                HasAlpha = HasAlpha,
                ImageHeight = ImageHeight,
                ImageWidth = ImageWidth,
                TextureWidth = TextureWidth,
                TextureHeight = TextureHeight,
                ColorType = ColorType
            };
            texture.DefaultTextureParameters();

            return texture;
        }

        object ICloneable.Clone()
        {
            return Clone();
        }

        public bool Equals(ITextureHolder other)
        {
            return other != null && ID == other.ID;
        }

        public override bool Equals(object obj)
        {
            if (obj is null) return false;
            if (ReferenceEquals(this, obj)) return true;
            if (obj.GetType() != GetType()) return false;
            return Equals((Texture)obj);
        }

        public override int GetHashCode()
        {
            return ID;
        }
    }
}
