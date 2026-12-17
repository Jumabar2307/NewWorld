using System;
using UnityEngine;

namespace NewWorld.Data
{
    /// <summary>
    /// Poderes de "dios" estilo WorldBox para intervenir sobre la isla.
    /// </summary>
    public enum GodPowerType : byte
    {
        Rain = 0,
        SeedRain = 1,
        Lightning = 2,
        Meteor = 3
    }

    [Serializable]
    public struct GodPowerDefinition
    {
        public GodPowerType power;
        public string displayName;
        public Color32 primaryColor;
        public Color32 secondaryColor;
        public Sprite icon;
    }

    /// <summary>
    /// Efecto visual breve en el mapa al invocar un poder (lluvia, rayo, meteorito).
    /// </summary>
    public struct PowerVisualEffect
    {
        public float x;
        public float y;
        public float radius;
        public float timeLeft;
        public float duration;
        public Color32 color;
    }
}
