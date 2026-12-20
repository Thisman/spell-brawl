// Pixel Art Assets - Will Tice / unTied Games.
namespace SpellBrawl
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class SpellView
    {
        const int Tile = 64, Frames = 8, Rows = 26;
        static readonly Art blast = new Art(0, 10, 48);
        static readonly Art bomb = new Art(10, 11, 32);
        static readonly Art eruption = new Art(21, 13, 64);
        static readonly Art shock = new Art(34, 10, 48);
        static readonly Art strike = new Art(44, 7, 64);
        static readonly Art frost = new Art(51, 10, 48);
        static readonly Art poison = new Art(61, 17, 64);
        static readonly Art heal = new Art(78, 16, 64);
        static readonly Art warp = new Art(94, 12, 64);
        static readonly Art stun = new Art(106, 16, 24);
        static readonly Art flame = new Art(122, 15, 64);
    }
}
