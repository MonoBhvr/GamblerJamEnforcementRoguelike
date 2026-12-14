internal static class EnemyAtlasLayout
{
    public const int Width = 2048;
    public const int Height = 544;
    public const int SheetCount = 1;

    public struct Entry
    {
        public string key;
        public bool boss;
        public int sheet;
        public int frames;
        public int cols;
        public int cell;
        public float u;
        public float v;
        public float cw;
        public float ch;
    }

    public static readonly Entry[] Entries =
    {
        new Entry { key = "user1", boss = false, sheet = 0, frames = 4, cols = 4, cell = 42, u = 0.8671875f, v = 0.47610294117647056f, cw = 0.021484375f, ch = 0.08088235294117647f },
        new Entry { key = "user2", boss = false, sheet = 0, frames = 4, cols = 4, cell = 42, u = 0.8271484375f, v = 0.6194852941176471f, cw = 0.021484375f, ch = 0.08088235294117647f },
        new Entry { key = "skeleton1", boss = false, sheet = 0, frames = 8, cols = 8, cell = 43, u = 0.1796875f, v = 0.8290441176470589f, cw = 0.02197265625f, ch = 0.08272058823529412f },
        new Entry { key = "skeleton2", boss = false, sheet = 0, frames = 8, cols = 8, cell = 43, u = 0.35546875f, v = 0.8290441176470589f, cw = 0.02197265625f, ch = 0.08272058823529412f },
        new Entry { key = "spider1", boss = false, sheet = 0, frames = 8, cols = 8, cell = 39, u = 0.0f, v = 0.9136029411764706f, cw = 0.02001953125f, ch = 0.07536764705882353f },
        new Entry { key = "spider2", boss = false, sheet = 0, frames = 8, cols = 8, cell = 39, u = 0.16015625f, v = 0.9136029411764706f, cw = 0.02001953125f, ch = 0.07536764705882353f },
        new Entry { key = "undead", boss = false, sheet = 0, frames = 8, cols = 8, cell = 49, u = 0.6279296875f, v = 0.6194852941176471f, cw = 0.02490234375f, ch = 0.09375f },
        new Entry { key = "bat1", boss = false, sheet = 0, frames = 8, cols = 8, cell = 38, u = 0.3203125f, v = 0.9136029411764706f, cw = 0.01953125f, ch = 0.07352941176470588f },
        new Entry { key = "bat2", boss = false, sheet = 0, frames = 8, cols = 8, cell = 38, u = 0.4765625f, v = 0.9136029411764706f, cw = 0.01953125f, ch = 0.07352941176470588f },
        new Entry { key = "mutantrat", boss = false, sheet = 0, frames = 8, cols = 8, cell = 46, u = 0.390625f, v = 0.7371323529411765f, cw = 0.0234375f, ch = 0.08823529411764706f },
        new Entry { key = "viper", boss = false, sheet = 0, frames = 8, cols = 8, cell = 44, u = 0.76171875f, v = 0.7371323529411765f, cw = 0.0224609375f, ch = 0.08455882352941177f },
        new Entry { key = "depths1", boss = false, sheet = 0, frames = 8, cols = 8, cell = 64, u = 0.609375f, v = 0.47610294117647056f, cw = 0.0322265625f, ch = 0.1213235294117647f },
        new Entry { key = "depths1v", boss = false, sheet = 0, frames = 8, cols = 8, cell = 62, u = 0.0f, v = 0.6194852941176471f, cw = 0.03125f, ch = 0.11764705882352941f },
        new Entry { key = "depths2", boss = false, sheet = 0, frames = 6, cols = 6, cell = 51, u = 0.47265625f, v = 0.6194852941176471f, cw = 0.02587890625f, ch = 0.0974264705882353f },
        new Entry { key = "potcreature", boss = false, sheet = 0, frames = 8, cols = 8, cell = 45, u = 0.578125f, v = 0.7371323529411765f, cw = 0.02294921875f, ch = 0.08639705882352941f },
        new Entry { key = "grass1", boss = false, sheet = 0, frames = 8, cols = 8, cell = 42, u = 0.53125f, v = 0.8290441176470589f, cw = 0.021484375f, ch = 0.08088235294117647f },
        new Entry { key = "grass1v", boss = false, sheet = 0, frames = 8, cols = 8, cell = 42, u = 0.703125f, v = 0.8290441176470589f, cw = 0.021484375f, ch = 0.08088235294117647f },
        new Entry { key = "imp", boss = false, sheet = 0, frames = 6, cols = 6, cell = 55, u = 0.8251953125f, v = 0.0f, cw = 0.02783203125f, ch = 0.10477941176470588f },
        new Entry { key = "elemental", boss = false, sheet = 0, frames = 8, cols = 8, cell = 88, u = 0.4736328125f, v = 0.0f, cw = 0.0439453125f, ch = 0.16544117647058823f },
        new Entry { key = "crab", boss = false, sheet = 0, frames = 8, cols = 8, cell = 55, u = 0.25f, v = 0.6194852941176471f, cw = 0.02783203125f, ch = 0.10477941176470588f },
        new Entry { key = "female", boss = false, sheet = 0, frames = 8, cols = 8, cell = 44, u = 0.0f, v = 0.8290441176470589f, cw = 0.0224609375f, ch = 0.08455882352941177f },
        new Entry { key = "silly", boss = false, sheet = 0, frames = 6, cols = 6, cell = 34, u = 0.6328125f, v = 0.9136029411764706f, cw = 0.017578125f, ch = 0.0661764705882353f },
        new Entry { key = "depthsboss", boss = true, sheet = 0, frames = 10, cols = 10, cell = 95, u = 0.0f, v = 0.0f, cw = 0.04736328125f, ch = 0.17830882352941177f },
        new Entry { key = "moose1", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.0f, v = 0.17830882352941177f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "moose2", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.31640625f, v = 0.17830882352941177f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "moose3", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.6328125f, v = 0.17830882352941177f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "moose4", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.0f, v = 0.3272058823529412f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "moose5", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.31640625f, v = 0.3272058823529412f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "moose6", boss = true, sheet = 0, frames = 8, cols = 8, cell = 79, u = 0.6328125f, v = 0.3272058823529412f, cw = 0.03955078125f, ch = 0.1488970588235294f },
        new Entry { key = "golem1", boss = true, sheet = 0, frames = 8, cols = 8, cell = 76, u = 0.0f, v = 0.47610294117647056f, cw = 0.0380859375f, ch = 0.14338235294117646f },
        new Entry { key = "golem2", boss = true, sheet = 0, frames = 8, cols = 8, cell = 76, u = 0.3046875f, v = 0.47610294117647056f, cw = 0.0380859375f, ch = 0.14338235294117646f },
        new Entry { key = "rocky", boss = true, sheet = 0, frames = 6, cols = 6, cell = 38, u = 0.875f, v = 0.8290441176470589f, cw = 0.01953125f, ch = 0.07352941176470588f },
        new Entry { key = "worm1", boss = true, sheet = 0, frames = 8, cols = 8, cell = 48, u = 0.0f, v = 0.7371323529411765f, cw = 0.0244140625f, ch = 0.09191176470588236f },
        new Entry { key = "worm2", boss = true, sheet = 0, frames = 8, cols = 8, cell = 48, u = 0.1953125f, v = 0.7371323529411765f, cw = 0.0244140625f, ch = 0.09191176470588236f },
    };
}
