using System;
using System.Collections.Generic;
using OpenTK.Mathematics;
using Sharp2D.Core.Interfaces;
using SkiaSharp;

namespace Sharp2D
{
    public class Light : IAttachable, IMoveable2d
    {
        internal Vector3 ShaderColor;
        private SKColor _color;
        private float _intense;

        /// <summary>
        /// <para>This property determines how the lighting is calculated on static sprites.</para>
        /// <para>Lights cannot be moved if they are static</para>
        /// </summary>
        public bool IsStatic { get; private set; }

        public LightType LightType { get; private set; }

        public SKColor Color
        {
            get
            {
                return _color;
            }
            set
            {
                _color = value;

                ShaderColor = new Vector3((_color.Red / 255f) * Intensity, (_color.Green / 255f) * Intensity, (_color.Blue / 255f) * Intensity);
            }
        }

        private GenericWorld _world;
        public GenericWorld World
        {
            get
            {
                return _world;
            }
            internal set
            {
                _world = value;
            }
        }

        private float x;
        private float y;
        public float X
        {
            get
            {
                return x;
            }
            set
            {
                if (IsStatic)
                    throw new InvalidOperationException("Static lights cannot be moved!");

                float ox = x;

                float dif = value - x;

                x = value;

                foreach (IAttachable attach in _children)
                {
                    attach.X += dif;
                }

                if (Moved != null) Moved(this, new OnMoveableMoved(this, ox, Y));
            }
        }
        public float Y
        {
            get
            {
                return y;
            }
            set
            {
                if (IsStatic)
                    throw new InvalidOperationException("Static lights cannot be moved!");

                float oy = y;

                float dif = value - y;

                y = value;

                foreach (IAttachable attach in _children)
                {
                    attach.Y += dif;
                }

                if (Moved != null) Moved(this, new OnMoveableMoved(this, X, oy));
            }
        }

        public float Width
        {
            get { return Radius*2; }
            set { Radius = value/2f; }
        }

        public float Height
        {
            get { return Radius * 2; }
            set { Radius = value / 2f; }
        }

        public event EventHandler<OnMoveableMoved> Moved;

        public Vector2 Vector2d
        {
            get
            {
                return new Vector2(X, Y);
            }
            set
            {
                X = value.X;
                Y = value.Y;
            }
        }

        public float Intensity
        {
            get
            {
                return _intense;
            }
            set
            {
                _intense = value;

                ShaderColor = new Vector3((_color.Red / 255f) * Intensity, (_color.Green / 255f) * Intensity, (_color.Blue / 255f) * Intensity);
            }
        }
        public float Radius { get; set; }

        /// <summary>Radius of the visible glow in world units. Zero disables it.</summary>
        public float GlowRadius { get; set; }

        /// <summary>Multiplies the visible glow only. The glow also follows Intensity.</summary>
        public float GlowStrength { get; set; } = 1f;

        public Light(float X, float Y, float Intensity, float Radius, SKColor color, LightType LightType)
        {
            this.X = X;
            this.Y = Y;
            this.Intensity = Intensity;
            this.Radius = Radius;
            this.Color = color;

            this.LightType = LightType;
            this.IsStatic = (LightType & LightType.Static) != 0;
        }

        public Light(float X, float Y, float Intensity, float Radius, LightType LightType) : this(X, Y, Intensity, Radius, SKColors.White, LightType) { }

        public Light(float X, float Y, float Intensity, LightType LightType) : this(X, Y, Intensity, 1f, LightType) { }

        public Light(float X, float Y, LightType LightType) : this(X, Y, 1f, 50f, LightType) { } //TODO Make good defaults for this

        public virtual void Load()
        {

        }

        public virtual void Unload()
        {

        }


        private List<IAttachable> _children = new List<IAttachable>();
        private List<IAttachable> _parents = new List<IAttachable>();
        public IList<IAttachable> Children
        {
            get { return _children; }
        }

        public IList<IAttachable> Parents
        {
            get { return _parents; }
        }

        public void Attach(IAttachable ToAttach)
        {
            if (_children.Contains(ToAttach))
                throw new ArgumentException("This attachable is already attached!");

            _children.Add(ToAttach);
            ToAttach.Parents.Add(this);
        }
    }

    [Flags]
    public enum LightType
    {
        Static = 0,
        Dynamic = 1,
        PointLight = 2,

        StaticPointLight = PointLight | Static,
        DynamicPointLight = PointLight | Dynamic
    }
}
