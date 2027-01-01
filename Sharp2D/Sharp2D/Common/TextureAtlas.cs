using Sharp2D.Core.Interfaces;

namespace Sharp2D.Common;

public class TextureAtlas : ITextureHolder
{
    public bool Equals(ITextureHolder other)
    {
        return other != null && other.ID == ID;
    }

    public object Clone()
    {
        throw new System.NotImplementedException();
    }

    public void Bind()
    {
        throw new System.NotImplementedException();
    }

    public int TextureWidth { get; }
    public int TextureHeight { get; }
    public bool HasAlpha { get; }
    public int ID { get; }
}