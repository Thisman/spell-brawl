using System.Collections.Generic;
using NUnit.Framework;

namespace SpellBrawl.Tests
{
    public sealed class CombatReplayTests
    {
        const string FileName = "Assets/SpellBrawl/Tests/Fixtures~/Battles.bin";

        static IEnumerable<TestCaseData> Cases()
        {
            foreach (var item in CombatReplay.Cases(FileName))
                yield return new TestCaseData(item.offset, item.size).SetName("Combat_" + item.name);
        }

        [TestCaseSource(nameof(Cases))]
        public void Replay(long offset, int size) => new CombatReplay().Run(FileName, offset, size);
    }
}
