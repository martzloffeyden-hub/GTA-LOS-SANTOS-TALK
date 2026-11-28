using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LosSantosTalk
{
    public enum NpcRole { Citizen, Police, Firefighter, Paramedic, Shopkeeper, Business, Worker, Beach, Homeless, Tourist }
    public enum Reaction { None, WalkAway, Flee, Fight, CallPolice, HandsUp, Arrest, GiveMoney, TakeMoney }
    public enum Place { Hospital, Police, Guns, Fuel, Store, Bar, Beach, Airport }

    // Who the passer-by is. Generated from the entity, so the same person keeps the same name.
    public sealed class NpcProfile
    {
        public string First = "", Last = "";
        public NpcRole Role;
        public bool Female, Local = true;
        public int Temper, Courage;
        public string Label { get { return First + " " + Last; } }
    }

    // What is really going on around you, read from the game when you speak.
    public sealed class Facts
    {
        public int Hour, Minute, Wanted, Fires, Cops, Bodies, ShotsAgoSec = -1;
        public string Weather = "", Street = "", Zone = "", ShotsWhere = "";
        public bool Rain, PlayerArmed, PlayerHurt, InVehicle;
        public float X, Y;
        public Func<float, float, string> StreetAt;
    }

    public sealed class Reply
    {
        public string Text = "", Speech = "CHAT_RESP";
        public Reaction React;
        public int Money;
    }

    public sealed class ConversationMemory
    {
        public int Turns, Trust, Insults, Threats;
        public bool Started;
        public string LastTopic = "", PlayerName = "";
        public DateTime LastSeen = DateTime.UtcNow;
        public readonly List<string> History = new List<string>();
    }

    public struct Landmark
    {
        public Place Kind; public string Name; public float X, Y;
        public Landmark(Place k, string n, float x, float y) { Kind = k; Name = n; X = x; Y = y; }
    }

    // No GTA references: deterministic, unit-tested dialogue logic.
    public sealed class DialogueBrain
    {
        private readonly Dictionary<long, ConversationMemory> memory = new Dictionary<long, ConversationMemory>();
        public int TrackedCharacters { get { return memory.Count; } }

        // ------------------------------------------------------------------ identity
        private static readonly string[] MaleNames = { "Marcus", "Diego", "Tyrone", "Kevin", "Luis", "Jamal", "Brandon", "Hector", "Dwayne", "Tommy", "Andre", "Carlos", "Ray", "Steve", "Omar", "Jesse", "Malik", "Frank", "Eddie", "Victor" };
        private static readonly string[] FemaleNames = { "Keisha", "Maria", "Ashley", "Tanya", "Rosa", "Brittany", "Jasmine", "Linda", "Carmen", "Nicole", "Shawna", "Gloria", "Megan", "Destiny", "Lupe", "Tiffany", "Denise", "Monica", "Yolanda", "Kayla" };
        private static readonly string[] LastNames = { "Reyes", "Johnson", "Nguyen", "Washington", "Garcia", "Miller", "Kim", "Hernandez", "Brooks", "Lopez", "Carter", "Martinez", "Davis", "Flores", "Jackson", "Ramirez", "Coleman", "Ortiz", "Walker", "Chen", "Sanchez", "Bennett", "Morales", "Harris", "Torres" };

        public static NpcProfile Profile(int handle, bool female, NpcRole role)
        {
            uint x = unchecked((uint)handle * 2654435761u);
            var p = new NpcProfile();
            p.Female = female;
            p.Role = role;
            p.First = female ? FemaleNames[x % (uint)FemaleNames.Length] : MaleNames[x % (uint)MaleNames.Length];
            x = unchecked(x * 1664525u + 1013904223u);
            p.Last = LastNames[x % (uint)LastNames.Length];
            x = unchecked(x * 1664525u + 1013904223u);
            p.Temper = (int)(x % 101u);
            x = unchecked(x * 1664525u + 1013904223u);
            p.Courage = (int)(x % 101u);
            if (role == NpcRole.Police || role == NpcRole.Firefighter) p.Courage = Math.Max(p.Courage, 75);
            x = unchecked(x * 1664525u + 1013904223u);
            p.Local = role != NpcRole.Tourist || x % 100u < 25u;
            return p;
        }

        public static string RoleName(NpcRole role, bool female)
        {
            switch (role)
            {
                case NpcRole.Police: return female ? "police officer" : "police officer";
                case NpcRole.Firefighter: return female ? "firefighter" : "firefighter";
                case NpcRole.Paramedic: return "paramedic";
                case NpcRole.Shopkeeper: return female ? "shopkeeper" : "shopkeeper";
                case NpcRole.Business: return female ? "executive" : "executive";
                case NpcRole.Worker: return female ? "worker" : "worker";
                case NpcRole.Beach: return "beach regular";
                case NpcRole.Homeless: return "homeless person";
                case NpcRole.Tourist: return female ? "tourist" : "tourist";
                default: return female ? "passer-by" : "passer-by";
            }
        }

        // ------------------------------------------------------------------ places (GTA coordinates)
        public static readonly Landmark[] Landmarks =
        {
            new Landmark(Place.Hospital, "the Pillbox Hill hospital", 298f, -584f),
            new Landmark(Place.Hospital, "the Mount Zonah Medical Center", -449f, -340f),
            new Landmark(Place.Hospital, "the Central Los Santos Medical Center", 340f, -1396f),
            new Landmark(Place.Hospital, "the Sandy Shores medical center", 1839f, 3672f),
            new Landmark(Place.Hospital, "the Paleto Bay care center", -247f, 6331f),
            new Landmark(Place.Police, "the Mission Row police station", 441f, -982f),
            new Landmark(Place.Police, "the Vespucci police station", -1092f, -808f),
            new Landmark(Place.Police, "the La Mesa police station", 826f, -1290f),
            new Landmark(Place.Police, "the Vinewood police station", 638f, 1f),
            new Landmark(Place.Police, "the Sandy Shores sheriff's office", 1853f, 3686f),
            new Landmark(Place.Police, "the Paleto Bay sheriff's office", -448f, 6008f),
            new Landmark(Place.Guns, "the Adam's Apple Ammu-Nation", 22f, -1107f),
            new Landmark(Place.Guns, "the Hawick Ammu-Nation", 252f, -50f),
            new Landmark(Place.Guns, "the La Mesa Ammu-Nation", 842f, -1033f),
            new Landmark(Place.Guns, "the Little Seoul Ammu-Nation", -662f, -935f),
            new Landmark(Place.Guns, "the Morningwood Ammu-Nation", -1306f, -394f),
            new Landmark(Place.Guns, "the Sandy Shores Ammu-Nation", 1693f, 3760f),
            new Landmark(Place.Guns, "the Paleto Bay Ammu-Nation", -330f, 6083f),
            new Landmark(Place.Fuel, "the Grove Street gas station", -70f, -1761f),
            new Landmark(Place.Fuel, "the Strawberry gas station", 265f, -1261f),
            new Landmark(Place.Fuel, "the Little Seoul gas station", -724f, -935f),
            new Landmark(Place.Fuel, "the Mirror Park gas station", 1208f, -1402f),
            new Landmark(Place.Fuel, "the Clinton Avenue gas station", 620f, 269f),
            new Landmark(Place.Fuel, "the Route 68 gas station", 49f, 2779f),
            new Landmark(Place.Fuel, "the Paleto Bay gas station", 1702f, 6418f),
            new Landmark(Place.Store, "the Innocence Boulevard 24/7", 25f, -1347f),
            new Landmark(Place.Store, "the Mirror Park 24/7", 1163f, -323f),
            new Landmark(Place.Store, "the Clinton Avenue 24/7", 374f, 326f),
            new Landmark(Place.Store, "the Little Seoul convenience store", -707f, -914f),
            new Landmark(Place.Store, "the Sandy Shores 24/7", 1961f, 3740f),
            new Landmark(Place.Store, "the Paleto Bay 24/7", 1729f, 6415f),
            new Landmark(Place.Bar, "the Tequi-la-la", -565f, 276f),
            new Landmark(Place.Bar, "the Bahama Mamas", -1388f, -586f),
            new Landmark(Place.Bar, "the Vanilla Unicorn", 129f, -1300f),
            new Landmark(Place.Bar, "the Yellow Jack", 1985f, 3053f),
            new Landmark(Place.Beach, "the Vespucci beach", -1500f, -1150f),
            new Landmark(Place.Beach, "the Del Perro pier", -1600f, -1030f),
            new Landmark(Place.Airport, "the Los Santos International Airport", -1037f, -2737f),
            new Landmark(Place.Airport, "the Sandy Shores airfield", 1747f, 3273f)
        };

        public static Landmark Nearest(Place kind, float x, float y)
        {
            Landmark best = Landmarks[0];
            float bestD = float.MaxValue;
            foreach (Landmark l in Landmarks)
            {
                if (l.Kind != kind) continue;
                float d = (l.X - x) * (l.X - x) + (l.Y - y) * (l.Y - y);
                if (d < bestD) { bestD = d; best = l; }
            }
            return best;
        }

        public static string Cardinal(float dx, float dy)
        {
            double a = Math.Atan2(dx, dy) * 180.0 / Math.PI;
            if (a < 0) a += 360.0;
            string[] n = { "the north", "the north-east", "the east", "the south-east", "the south", "the south-west", "the west", "the north-west" };
            return n[(int)((a + 22.5) / 45.0) % 8];
        }

        public static string DistancePhrase(float m)
        {
            if (m < 120f) return "right there, " + (int)(Math.Round(m / 10f) * 10) + " m";
            if (m < 1000f) return "about " + (int)(Math.Round(m / 50f) * 50) + " m";
            return "about " + (m / 1000f).ToString("0.0", CultureInfo.GetCultureInfo("en-US")) + " km";
        }

        public static string Directions(Place kind, Facts f, NpcProfile npc)
        {
            if (!npc.Local) return "Sorry, I'm not from around here... I'm looking for my own way.";
            Landmark l = Nearest(kind, f.X, f.Y);
            float dx = l.X - f.X, dy = l.Y - f.Y, d = (float)Math.Sqrt(dx * dx + dy * dy);
            string street = f.StreetAt != null ? f.StreetAt(l.X, l.Y) : "";
            string s = "The closest is " + l.Name + ", " + DistancePhrase(d) + " toward " + Cardinal(dx, dy) + (string.IsNullOrEmpty(street) ? "" : ", on " + street) + ".";
            if (d > 2500f && !f.InVehicle) s += " It's far on foot, take a taxi.";
            return s;
        }

        // ------------------------------------------------------------------ text helpers
        public static string Clean(string value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var b = new StringBuilder(value.Length);
            foreach (char ch in value) b.Append(ch == '~' || char.IsControl(ch) ? ' ' : ch);
            string text = b.ToString().Trim();
            return text.Length > maxLength ? text.Substring(0, maxLength) : text;
        }

        public static string Normalize(string input)
        {
            string normalized = (input ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var b = new StringBuilder();
            foreach (char c in normalized)
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(c);
            return b.ToString().Normalize(NormalizationForm.FormC).Replace('\'', ' ').Replace('’', ' ');
        }

        private static bool Has(string text, params string[] phrases)
        {
            foreach (string p in phrases) if (text.Contains(p)) return true;
            return false;
        }

        public ConversationMemory GetMemory(long key, NpcProfile npc)
        {
            ConversationMemory state;
            if (!memory.TryGetValue(key, out state))
            {
                if (memory.Count >= 120) Prune();
                state = new ConversationMemory();
                state.Trust = npc == null ? 0 : (npc.Temper - 50) / 2;
                memory[key] = state;
            }
            return state;
        }

        private void Prune()
        {
            long oldestKey = 0;
            DateTime oldest = DateTime.MaxValue;
            foreach (var item in memory) if (item.Value.LastSeen < oldest) { oldest = item.Value.LastSeen; oldestKey = item.Key; }
            memory.Remove(oldestKey);
        }

        public string GetTranscript(long key)
        {
            ConversationMemory state;
            return memory.TryGetValue(key, out state) ? string.Join("\n", state.History.ToArray()) : "";
        }

        public void ReplaceLatestAnswer(long key, string answer)
        {
            ConversationMemory state;
            answer = Clean(answer, 235);
            if (answer.Length == 0 || !memory.TryGetValue(key, out state)) return;
            if (state.History.Count > 0) state.History[state.History.Count - 1] = "NPC: " + answer;
        }

        // First words when you walk up to someone.
        public Reply Opening(long key, NpcProfile npc, Facts f)
        {
            ConversationMemory m = GetMemory(key, npc);
            bool again = m.Started && (DateTime.UtcNow - m.LastSeen).TotalMinutes > 2;
            m.Started = true;
            m.LastSeen = DateTime.UtcNow;
            var r = new Reply { Speech = "GENERIC_HI" };
            if (m.Trust <= -40) { r.Text = "You again? Leave me alone."; r.React = Reaction.WalkAway; r.Speech = "GENERIC_INSULT_HIGH"; return r; }
            if (f.PlayerArmed && npc.Role != NpcRole.Police) { r.Text = "Whoa whoa... put that away, I didn't do anything!"; r.Speech = "GENERIC_FRIGHTENED_HIGH"; return r; }
            if (npc.Role == NpcRole.Police && f.Wanted > 0) { r.Text = "You! Hands where I can see them!"; r.React = Reaction.Arrest; r.Speech = "GENERIC_INSULT_HIGH"; return r; }
            if (f.PlayerHurt) { r.Text = "Hey, you're hurt! Are you going to be ok? " + Directions(Place.Hospital, f, npc); return r; }
            if (again) { r.Text = m.PlayerName.Length > 0 ? "Hey, " + m.PlayerName + "! Hi again." : "You again! We already talked earlier."; return r; }
            if (f.Hour >= 23 || f.Hour < 5) { r.Text = npc.Temper < 40 ? "What? It's late, what do you want?" : "Good evening... you're out late too."; return r; }
            r.Text = npc.Temper < 30 ? "Yeah?" : f.Rain ? "Hi. Lousy weather, huh?" : "Hi, can I help you?";
            return r;
        }

        // ------------------------------------------------------------------ answers
        public Reply Talk(long key, NpcProfile npc, string userText, Facts f)
        {
            ConversationMemory m = GetMemory(key, npc);
            string clean = Clean(userText, 160);
            var r = new Reply();
            if (clean.Length == 0) return r;
            string t = Normalize(clean);
            m.Turns++;
            m.LastSeen = DateTime.UtcNow;
            Answer(npc, m, t, clean, f, r);
            m.History.Add("Player: " + clean);
            m.History.Add("NPC: " + r.Text);
            if (m.History.Count > 16) m.History.RemoveRange(0, 2);
            r.Text = Clean(r.Text, 235);
            return r;
        }

        private static void Answer(NpcProfile npc, ConversationMemory m, string t, string raw, Facts f, Reply r)
        {
            bool cop = npc.Role == NpcRole.Police;
            // ---- robbery at gunpoint
            if (f.PlayerArmed && !cop && Has(t, "your money", "your cash", "hand it over", "empty your pockets", "your wallet", "give me everything"))
            {
                r.Text = "OK OK! Here, take everything, don't hurt me!";
                r.Money = 20 + (npc.Temper * 7) % 90;
                r.React = Reaction.GiveMoney;
                r.Speech = "GENERIC_FRIGHTENED_HIGH";
                m.Trust = -100;
                return;
            }
            // ---- threats
            if (Has(t, "i will kill you", "i ll kill you", "you re dead", "i will beat you up", "kill you", "you will die"))
            {
                m.Threats++;
                m.Trust -= 50;
                if (cop) { r.Text = "Threatening an officer? You just made a big mistake."; r.React = Reaction.Arrest; r.Speech = "GENERIC_INSULT_HIGH"; return; }
                if (npc.Courage > 70) { r.Text = "Oh yeah? Go ahead, try it!"; r.React = Reaction.Fight; r.Speech = "GENERIC_INSULT_HIGH"; return; }
                r.Text = npc.Courage > 40 ? "You're crazy! I'm calling the cops!" : "Help! He's insane!";
                r.React = npc.Courage > 40 ? Reaction.CallPolice : Reaction.Flee;
                r.Speech = "GENERIC_FRIGHTENED_HIGH";
                return;
            }
            // ---- insults
            if (Has(t, "asshole", "bitch", "moron", "idiot", "stupid", "shut up", "shut your mouth", "son of a", "fuck you", "bastard", "slut", "jerk "))
            {
                m.Insults++;
                m.Trust -= 25;
                r.Speech = "GENERIC_INSULT_HIGH";
                if (cop) { r.Text = m.Insults > 1 ? "Contempt of cop. You will spend the rest of the day in a cell." : "Watch your language."; if (m.Insults > 1) r.React = Reaction.Arrest; return; }
                if (m.Insults > 1 && npc.Courage > 60 && npc.Temper < 50) { r.Text = "You looking for trouble? You'll find it!"; r.React = Reaction.Fight; return; }
                if (m.Insults > 1) { r.Text = "Go to hell, I'm not wasting my time with you."; r.React = Reaction.WalkAway; return; }
                r.Text = npc.Temper < 40 ? "Say that again, I dare you?" : "Whoa, calm down. I didn't do anything to you.";
                return;
            }
            if (m.Trust <= -40) { r.Text = "I have nothing more to say to you."; r.React = Reaction.WalkAway; return; }
            // ---- a cop and you are wanted
            if (cop && f.Wanted > 0) { r.Text = "You think I'll chat with a suspect? Hands up!"; r.React = Reaction.Arrest; return; }
            if (Has(t, "goodbye", "see you", "have a nice day", "have a good evening", "bye", "ciao", "see you soon"))
            {
                r.Speech = "GENERIC_BYE";
                r.Text = (m.PlayerName.Length > 0 ? "See you " + m.PlayerName + ". " : "See you. ") + (f.Hour >= 21 || f.Hour < 5 ? "Watch yourself on the way home." : "Have a nice day.");
                r.React = Reaction.WalkAway;
                return;
            }
            if (Has(t, "thanks", "thank you"))
            {
                m.Trust += 5;
                r.Speech = "GENERIC_THANKS";
                r.Text = "You're welcome.";
                return;
            }
            if (Has(t, "my name is", "i m", "i am", "call me"))
            {
                string name = NameAfter(raw);
                if (name.Length > 0) m.PlayerName = name;
                m.Trust += 5;
                r.Text = "Nice to meet you" + (name.Length > 0 ? " " + name : "") + ". I'm " + npc.First + ".";
                return;
            }
            if (Has(t, "your name", "what s your name", "what is your name", "who are you", "who am i talking to", "who the hell are you"))
            {
                r.Text = m.Trust < -10 ? "None of your business." : "I'm " + npc.First + ". " + Job(npc);
                return;
            }
            if (Has(t, "hello", "good morning", "good evening", "hi there", "hiya", "howdy", "greetings"))
            {
                r.Speech = "GENERIC_HI";
                r.Text = m.PlayerName.Length > 0 ? "Hi " + m.PlayerName + "!" : "Hi.";
                return;
            }
            if (Has(t, "what time", "the time", "what time is it"))
            {
                r.Text = "It's " + f.Hour + ":" + f.Minute.ToString("00") + "." + (f.Hour >= 23 || f.Hour < 5 ? " You should go home." : "");
                return;
            }
            if (Has(t, "weather", "what s the weather", "going to rain", "raining", "sunny", "hot out", "cold out"))
            {
                r.Text = "Look around: " + f.Weather + "." + (f.Rain ? " I didn't even bring an umbrella." : "");
                return;
            }
            // ---- directions to real places
            Place place;
            if (WantsPlace(t, out place)) { r.Text = Directions(place, f, npc); m.Trust += 2; return; }
            // ---- what happened around here (from what is really going on)
            if (Has(t, "what s new", "what happened", "what s going on", "gunshots", "shots", "fire", "smoke", "what was that", "news"))
            {
                r.Text = News(npc, f);
                return;
            }
            if (Has(t, "how are you", "how are you doing", "how do you do", "how s it going", "you ok"))
            {
                r.Text = Mood(npc, f, m);
                return;
            }
            if (Has(t, "work", "job", "profession", "what do you do", "for a living"))
            {
                r.Text = Job(npc);
                return;
            }
            // ---- asking for something
            if (Has(t, "a smoke", "a cigarette", "a light", "a lighter"))
            {
                bool yes = m.Trust >= 0 && npc.Temper > 45;
                r.Text = yes ? "Here, keep the pack, I'm quitting." : "Buy your own smokes.";
                if (yes) m.Trust += 3;
                return;
            }
            if (Has(t, "some money", "some cash", "a dollar", "a few dollars", "lend me", "help me out", "hand it over"))
            {
                if (npc.Role == NpcRole.Homeless) { r.Text = "You're asking the wrong person, pal."; return; }
                bool gives = m.Trust >= 15 && npc.Temper > 55;
                r.Text = gives ? "Fine... here, 5 dollars. Don't pay me back, it's a gift." : "I'm not a bank.";
                if (gives) { r.React = Reaction.GiveMoney; r.Money = 5; m.Trust -= 5; }
                return;
            }
            if (Has(t, "i give you", "here take this", "a gift for you", "here you go"))
            {
                r.React = Reaction.TakeMoney;
                r.Money = 20;
                m.Trust += 25;
                r.Speech = "GENERIC_THANKS";
                r.Text = npc.Role == NpcRole.Homeless ? "Thank you... really, thank you. God bless you." : "Uh... thanks? That's kind of you.";
                return;
            }
            if (Has(t, "nice", "you re cool", "handsome", "beautiful", "pretty", "you re funny", "classy"))
            {
                m.Trust += 10;
                r.Text = npc.Temper < 35 ? "Yeah, yeah. What do you actually want?" : "Ha, thanks. That's nice to hear.";
                return;
            }
            if (Has(t, "police", "cop", "cops", "patrol"))
            {
                r.Text = cop ? "We're here to protect people. Anything to report?" :
                    f.Cops >= 3 ? "They're everywhere today, I don't know what they're after." : f.Cops > 0 ? "There's one not far." : Directions(Place.Police, f, npc);
                return;
            }
            if (Has(t, "joke", "funny", "make me laugh"))
            {
                r.Text = "The best joke in Los Santos? The price of rent.";
                return;
            }
            r.Text = m.Turns == 1 ? "Uh... yeah? What exactly do you want?" :
                npc.Temper < 35 ? "I've got other things to do, you know." : "Hmm. So?";
        }

        public static bool WantsPlace(string t, out Place place)
        {
            place = Place.Hospital;
            bool ask = Has(t, "where is", "where can i find", "where s there", "is there a", "where s the", "the nearest", "the closest", "how do i get", "i m looking for", "directions", "way to");
            if (!ask) return false;
            if (Has(t, "hospital", "doctor", "emergency")) { place = Place.Hospital; return true; }
            if (Has(t, "police station", "police", "sheriff")) { place = Place.Police; return true; }
            if (Has(t, "gun shop", "ammu", "weapon", "gun")) { place = Place.Guns; return true; }
            if (Has(t, "gas", "station", "fuel")) { place = Place.Fuel; return true; }
            if (Has(t, "store", "convenience", "24/7", "grocery", "something to eat")) { place = Place.Store; return true; }
            if (Has(t, "bar", "drink", "club", "pub")) { place = Place.Bar; return true; }
            if (Has(t, "beach", "the sea", "ocean")) { place = Place.Beach; return true; }
            if (Has(t, "airport", "plane")) { place = Place.Airport; return true; }
            return false;
        }

        public static string News(NpcProfile npc, Facts f)
        {
            if (f.ShotsAgoSec >= 0 && f.ShotsAgoSec < 600)
                return "Didn't you hear? Gunshots " + Math.Max(1, f.ShotsAgoSec / 60) + " min ago" + (string.IsNullOrEmpty(f.ShotsWhere) ? "" : ", over by " + f.ShotsWhere) + ". Everyone started running.";
            if (f.Fires > 0) return "Something's burning nearby, didn't you see the smoke? I hope the firefighters are coming.";
            if (f.Bodies > 0) return "There's someone on the ground over there... not moving. I don't dare go look.";
            if (f.Wanted > 0) return "The cops are looking for someone around here. It's not you, is it?";
            if (f.Cops >= 3) return "Cops everywhere today, it doesn't feel good.";
            if (f.Rain) return "Nothing, except this rain. Everybody's staying under cover.";
            if (f.Hour >= 7 && f.Hour < 9) return "Same as every morning: jams on the 405 and everybody's late.";
            if (f.Hour >= 17 && f.Hour < 20) return "Rush hour. The whole " + (string.IsNullOrEmpty(f.Zone) ? "neighborhood" : f.Zone) + " heads home at the same time.";
            return "Quiet. Well, quiet for " + (string.IsNullOrEmpty(f.Zone) ? "Los Santos" : f.Zone) + ".";
        }

        public static string Mood(NpcProfile npc, Facts f, ConversationMemory m)
        {
            if (m.Trust < -10) return "It was better before you came.";
            if (f.Rain) return "Soaked, but fine.";
            if (f.Hour < 6) return "Exhausted. I should have gone home two hours ago.";
            if (npc.Role == NpcRole.Homeless) return "Getting by. The nights are hard.";
            if (npc.Role == NpcRole.Worker) return "My back is killing me, but payday is Friday.";
            return npc.Temper > 60 ? "Great! And you?" : "I'm fine, I'm fine.";
        }

        public static string Job(NpcProfile npc)
        {
            switch (npc.Role)
            {
                case NpcRole.Police: return "LSPD. I'm on patrol.";
                case NpcRole.Firefighter: return "Firefighter, Davis station.";
                case NpcRole.Paramedic: return "Paramedic. Twelve-hour shifts.";
                case NpcRole.Shopkeeper: return "I run the shop, seven days a week.";
                case NpcRole.Business: return "I work in an office in Downtown. Spreadsheets all day.";
                case NpcRole.Worker: return "I'm on a construction site nearby. We're pouring a slab this week.";
                case NpcRole.Beach: return "Me? I'm enjoying life. Work is for other people.";
                case NpcRole.Homeless: return "I'm looking for a job. Nobody hires a guy like me.";
                case NpcRole.Tourist: return "I'm on vacation! I came to see the Vinewood sign.";
                default: return npc.Temper > 50 ? "I work around here, nothing exciting." : "Why do you want to know?";
            }
        }

        private static string NameAfter(string raw)
        {
            string[] keys = { "my name is", "i'm", "i am", "call me", "it's", "name's" };
            raw = raw.Replace('’', '\'');
            string low = raw.ToLowerInvariant();
            foreach (string k in keys)
            {
                int i = low.LastIndexOf(k, StringComparison.Ordinal);
                if (i < 0) continue;
                string rest = raw.Substring(i + k.Length).Trim();
                int sp = rest.IndexOfAny(new[] { ' ', ',', '.', '!', '?' });
                if (sp > 0) rest = rest.Substring(0, sp);
                if (rest.Length < 2 || rest.Length > 20) return "";
                return char.ToUpperInvariant(rest[0]) + rest.Substring(1);
            }
            return "";
        }
    }
}
