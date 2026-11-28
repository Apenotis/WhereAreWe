namespace WhereAreWe.EyeOfTheBeholder
{
    internal sealed class DosEobLayout
    {
        internal byte[] Signature { get; private set; }
        internal int PositionOffset { get; private set; }
        internal int WallFeaturesOffset { get; private set; }
        internal int WallFlagsOffset { get; private set; }
        internal int WallVmpOffset { get; private set; }
        internal int SceneWallClipOffset { get; private set; }
        internal int SceneDoorClipOffset { get; private set; }
        internal int VisibleTilesOffset { get; private set; }
        internal int MonsterOffset { get; private set; }
        internal int MapOffset { get; private set; }
        internal int PartyOffset { get; private set; }
        internal int ItemsOffset { get; private set; }
        internal int MageNamesOffset { get; private set; }
        internal int ClericNamesOffset { get; private set; }
        internal int DataSegmentFromSignature { get; private set; }
        internal int SaveNameOffset { get; private set; }
        internal int ItemNamesOffset { get; private set; }

        // German retail 1.4.
        internal static readonly DosEobLayout German = new DosEobLayout
        {
            Signature = new byte[]
            {
                0x8b, 0x1e, 0x2c, 0x00, 0x8e, 0xda, 0xa3, 0x7d, 0x00, 0x8c, 0x06, 0x7b, 0x00,
                0x89, 0x1e, 0x77, 0x00, 0x89, 0x2e, 0x8f, 0x00, 0xe8, 0x1a, 0x01, 0xc4, 0x3e,
                0x75, 0x00, 0x8b, 0xc7, 0x8b, 0xd8, 0xb9, 0xff, 0x7f, 0xfc, 0xf2
            },
            PositionOffset = 0x7534,
            WallFeaturesOffset = 0x09FC,
            WallFlagsOffset = 0x0A42,
            WallVmpOffset = 0x0970,
            SceneWallClipOffset = 0x55A2,
            SceneDoorClipOffset = 0x56E6,
            VisibleTilesOffset = 0x94D0,
            MonsterOffset = 0x7590,
            MapOffset = 0xA39C,
            PartyOffset = 0xE088,
            ItemsOffset = 0x78D8,
            MageNamesOffset = 0x126E,
            ClericNamesOffset = 0x13A8,
            DataSegmentFromSignature = 0x21A40,
            SaveNameOffset = 0x4EE7,
            ItemNamesOffset = -0x2080,
        };

        // English GOG offline installer 1.7 (28044).
        internal static readonly DosEobLayout English = new DosEobLayout
        {
            Signature = new byte[]
            {
                0x8b, 0x1e, 0x2c, 0x00, 0x8e, 0xda, 0xa3, 0x7b, 0x00, 0x8c, 0x06, 0x79, 0x00,
                0x89, 0x1e, 0x75, 0x00, 0x89, 0x2e, 0x8d, 0x00, 0xe8, 0x0e, 0x01, 0xc4, 0x3e,
                0x73, 0x00, 0x8b, 0xc7, 0x8b, 0xd8, 0xb9, 0xff, 0x7f, 0xfc, 0xf2
            },
            PositionOffset = 0xFBC8,
            WallFeaturesOffset = 0x1905,
            WallFlagsOffset = 0x194B,
            WallVmpOffset = 0x1879,
            SceneWallClipOffset = 0x6B82,
            SceneDoorClipOffset = 0x6CC6,
            VisibleTilesOffset = 0xA9C8,
            MonsterOffset = 0x8A9E,
            MapOffset = 0xB894,
            PartyOffset = 0xF580,
            ItemsOffset = 0x8DD0,
            MageNamesOffset = 0x29F1,
            ClericNamesOffset = 0x2B13,
            DataSegmentFromSignature = 0x212D0,
            SaveNameOffset = 0x2592,
            ItemNamesOffset = -0x2060,
        };

        private DosEobLayout() { }
    }
}
