using System;

namespace Sharp2D.Core.Interfaces;

public interface ITextureHolder : IEquatable<ITextureHolder>, ICloneable
{
    void Bind();
    
    int TextureWidth { get; }
    
    int TextureHeight { get; }
    
    bool HasAlpha { get; }
    
    int ID { get; }
}