using System;
using LosSantosTalk;

public static class Tests
{
    static int count;
    static void Check(bool ok, string name)
    {
        count++;
        if (!ok) throw new Exception("FAILED " + name);
        Console.WriteLine("PASS " + name);
    }

    static Facts Downtown()
    {
        var f = new Facts { Hour = 14, Minute = 5, Weather = "bright sun", X = 430f, Y = -975f, Zone = "Mission Row" };
        f.StreetAt = (x, y) => "Atlee Street";
        return f;
    }

    public static int Main()
    {
        try
        {
            Check(DialogueBrain.Normalize("Été à Los Santos!") == "ete a los santos!", "remove accents");
            Check(DialogueBrain.Clean("~red\nabc", 20).IndexOf('~') < 0 && DialogueBrain.Clean("1234567890", 4) == "1234", "subtitle sanitizer");

            NpcProfile a = DialogueBrain.Profile(777, false, NpcRole.Citizen), a2 = DialogueBrain.Profile(777, false, NpcRole.Citizen);
            Check(a.Label == a2.Label && a.First.Length > 0 && a.Last.Length > 0, "same person keeps the same name");
            Check(DialogueBrain.Profile(778, true, NpcRole.Police).Courage >= 75, "cops are not timid");

            // real directions
            Landmark h = DialogueBrain.Nearest(Place.Hospital, 430f, -975f);
            Check(h.Name.Contains("Pillbox"), "nearest hospital from Mission Row is Pillbox (" + h.Name + ")");
            Check(DialogueBrain.Nearest(Place.Police, 1850f, 3690f).Name.Contains("Sandy"), "Sandy Shores sheriff");
            Check(DialogueBrain.Cardinal(1f, 1f) == "the north-east" && DialogueBrain.Cardinal(0f, -1f) == "the south", "cardinal");
            Check(DialogueBrain.DistancePhrase(80f).Contains("right there") && DialogueBrain.DistancePhrase(3200f).Contains("3.2 km"), "distance phrase");
            NpcProfile local = DialogueBrain.Profile(10, false, NpcRole.Citizen);
            string dir = DialogueBrain.Directions(Place.Hospital, Downtown(), local);
            Check(dir.Contains("Pillbox") && dir.Contains("Atlee Street") && dir.Contains(" m"), "directions name street and distance: " + dir);
            var lost = new NpcProfile { First = "Tom", Last = "X", Role = NpcRole.Tourist, Local = false };
            Check(DialogueBrain.Directions(Place.Hospital, Downtown(), lost).Contains("not from around here"), "a tourist does not know the way");
            Place p;
            Check(DialogueBrain.WantsPlace("where is the nearest hospital", out p) && p == Place.Hospital, "understands a directions question");
            Check(!DialogueBrain.WantsPlace("i like the hospital", out p), "no question, no directions");

            // world facts
            var shots = Downtown(); shots.ShotsAgoSec = 130; shots.ShotsWhere = "Grove Street";
            Check(DialogueBrain.News(local, shots).Contains("2 min") && DialogueBrain.News(local, shots).Contains("Grove Street"), "talks about the real gunfire");
            var fire = Downtown(); fire.Fires = 2;
            Check(DialogueBrain.News(local, fire).Contains("smoke"), "talks about the real fire");

            var b = new DialogueBrain();
            NpcProfile n = DialogueBrain.Profile(42, false, NpcRole.Citizen);
            n.Temper = 70; n.Courage = 30;
            Check(b.Talk(1, n, "what time is it?", Downtown()).Text.Contains("14:05"), "tells the real time");
            Reply named = b.Talk(1, n, "I'm Alex", Downtown());
            Check(named.Text.Contains("Alex") && named.Text.Contains(n.First), "learns your name");
            Check(b.Talk(1, n, "hello", Downtown()).Text.Contains("Alex"), "remembers your name");

            // consequences
            var armed = Downtown(); armed.PlayerArmed = true;
            Reply rob = b.Talk(2, n, "give me your money", armed);
            Check(rob.React == Reaction.GiveMoney && rob.Money > 0, "robbed at gunpoint hands over money");
            Check(b.Talk(3, n, "i will kill you", Downtown()).React == Reaction.Flee, "timid person flees a threat");
            NpcProfile brave = DialogueBrain.Profile(43, false, NpcRole.Citizen); brave.Courage = 90; brave.Temper = 20;
            Check(b.Talk(4, brave, "i will kill you", Downtown()).React == Reaction.Fight, "brave person fights back");
            Check(b.Talk(5, brave, "asshole", Downtown()).React == Reaction.None && b.Talk(5, brave, "moron", Downtown()).React == Reaction.Fight, "second insult starts a fight");
            NpcProfile cop = DialogueBrain.Profile(44, false, NpcRole.Police);
            var wanted = Downtown(); wanted.Wanted = 2;
            Check(b.Opening(6, cop, wanted).React == Reaction.Arrest, "a cop arrests a wanted suspect");
            Check(b.Talk(7, n, "goodbye", Downtown()).React == Reaction.WalkAway, "goodbye ends it");
            Check(b.Talk(8, n, "i give you 20 dollars", Downtown()).React == Reaction.TakeMoney, "you can give money");

            Console.WriteLine("ALL_TESTS_PASSED " + count);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
