using System;
using System.Collections.Generic;

namespace CyberDuel.V4
{
    public sealed class DeliveryFile
    {
        public string Name { get; }
        public string Channel { get; }
        public int Size { get; }
        public string Seal { get; }
        public int Sprite { get; }
        public string SizeClass => Size < 64 ? "ligero" : "pesado";

        internal DeliveryFile(string name, string channel, int size, string seal, int sprite)
        {
            Name = name;
            Channel = channel;
            Size = size;
            Seal = seal;
            Sprite = sprite;
        }
    }

    public sealed class DeliveryManifest
    {
        private static readonly string[] Channels = { "Lumen", "Delta", "Órbita", "Vega" };
        private static readonly string[] Names = { "mirage", "flux", "helix", "iris", "lattice", "echo", "prism", "veil", "orbit", "vertex", "pulse", "trace" };
        private static readonly int[] Sprites = { 24, 25, 26, 27, 32, 33, 14, 19, 15, 36, 34, 8 };
        public DeliveryFile[] Files { get; }
        public int[] Order { get; }
        public string[] Commands { get; }

        public DeliveryManifest(int seed, bool expert)
        {
            var random = new Random(seed);
            int stages = expert ? 4 : 3;
            var files = new List<DeliveryFile>();
            var required = new List<DeliveryFile>();
            var names = (string[])Names.Clone();
            Shuffle(names, random);
            var sprites = (int[])Sprites.Clone();
            Shuffle(sprites, random);
            var channels = (string[])Channels.Clone();
            Shuffle(channels, random);
            for (int stage = 0; stage < stages; stage++)
            {
                string seal = random.Next(0x10, 0xF0).ToString("X2");
                bool light = random.Next(2) == 0;
                int variants = expert ? 3 : 2;
                for (int variant = 0; variant < variants; variant++)
                {
                    int fileIndex = files.Count;
                    bool candidateLight = variant == 1 ? !light : light;
                    int size = candidateLight ? random.Next(18, 62) : random.Next(68, 145);
                    string tail = variant == 2 ? (Convert.ToInt32(seal, 16) ^ 0x0F).ToString("X2") : seal;
                    var file = new DeliveryFile(names[fileIndex] + "." + (random.Next(2) == 0 ? "arc" : "pkt"),
                        channels[stage], size, random.Next(16, 255).ToString("X2") + "-" + tail, sprites[fileIndex]);
                    files.Add(file);
                    if (variant == 0) required.Add(file);
                }
            }
            Files = files.ToArray();
            Shuffle(Files, random);
            Order = required.ConvertAll(file => Array.IndexOf(Files, file)).ToArray();
            Commands = expert
                ? new[] { "shield --activate relay", "scan --incoming vector", "quarantine --enable inbox", "firewall --lock relay" }
                : new[] { "shield --activate", "scan --incoming", "quarantine --enable", "firewall --lock" };
        }

        public string Clue(int slot, bool expert)
        {
            var file = Files[Order[slot]];
            return file.Channel + "  ·  " + (file.Size < 64 ? "< 64 KiB" : "≥ 64 KiB") +
                (expert ? "  ·  sello " + file.Seal.Substring(3) : "");
        }

        private static void Shuffle<T>(T[] items, Random random)
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }
    }
}
