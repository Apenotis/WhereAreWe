using System;

namespace WhereAreWe.EyeOfTheBeholder
{
    internal interface IEobLiveSession : IDisposable
    {
        bool TryRead(out DungeonPosition position);
        bool TryReadMap(out DungeonPosition position, out DungeonGeometry geometry);
        EobCharacter[] ReadParty();
        EobPartyDetails ReadPartyDetails(EobCharacter character);
        EobEncounter[] ReadEncounters(DungeonPosition position, DungeonGeometry geometry);
    }
}
