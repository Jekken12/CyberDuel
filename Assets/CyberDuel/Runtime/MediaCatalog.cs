using System;
using UnityEngine;

namespace CyberDuel.V4
{
    public sealed class MediaCatalog : ScriptableObject
    {
        [Serializable]
        public struct Picture
        {
            public string name;
            public Sprite sprite;
        }

        [SerializeField] private Picture[] pictures = Array.Empty<Picture>();
        public void Configure(Picture[] entries) => pictures = entries;

        public Sprite Get(string name)
        {
            foreach (var picture in pictures)
                if (picture.name == name) return picture.sprite;
            throw new ArgumentException("Recurso de arte desconocido: " + name, nameof(name));
        }
    }
}
