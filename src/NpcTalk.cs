using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using GTA;
using GTA.Chrono;
using GTA.Math;
using GTA.Native;
using Screen = GTA.UI.Screen;

namespace LosSantosTalk
{
    // Los Santos Talk 2 "Street Talk".
    // Every passer-by has a name, a job, a temper and a memory of you. What they say comes from
    // what is really happening: the actual time and weather, real directions to the nearest
    // hospital or station with distance and street, the shots fired two minutes ago, the smoke
    // down the road, the cops everywhere. Words have consequences: insult them and they walk off
    // or fight, threaten them and they run or call the police, rob them at gunpoint and they hand
    // over their wallet, then report you. A cop who recognises a suspect arrests you.
    public sealed class NpcTalk : Script
    {
        private readonly DialogueBrain brain = new DialogueBrain();
        private readonly string log = @"scripts\LosSantosTalk.log";
        private Ped nearby, current, caller;
        private long currentKey;
        private NpcProfile profile;
        private bool enabled = true, aiEnabled, chatting, talkHeld, toggleHeld, closeHeld;
        private const string BridgeUrl = "http://127.0.0.1:38987/reply";
        private Task<string> pending;
        private string pendingFallback = "";
        private long pendingKey;
        private int nextScan, nextShots, lastShotsAt = -1000000, callAt, fightUntil;
        private Ped fighter;

        // Fights started by an insult never kill you: he keeps to his fists and walks off at half your health.
        private void WatchFight(Ped me, int now)
        {
            Ped f = fighter;
            if (!f.Exists() || f.IsDead || now > fightUntil) { fighter = null; return; }
            if (f.Weapons.Current.Hash != WeaponHash.Unarmed) Function.Call(Hash.SET_CURRENT_PED_WEAPON, f, (uint)WeaponHash.Unarmed, true);
            int floor = me.MaxHealth > 100 ? 100 : 0;   // the player dies at 100 health
            if ((me.Health - floor) * 2 >= me.MaxHealth - floor) return;
            f.Task.ClearAll();
            f.Task.Wander();
            Screen.ShowSubtitle("He leaves you on the ground and walks away.", 3000);
            Log("FIGHT_END player hurt");
            fighter = null;
        }
        private string lastShotsWhere = "";
        private static Dictionary<int, NpcRole> roles;

        public NpcTalk()
        {
            Interval = 0;
            try
            {
                var c = ScriptSettings.Load(@"scripts\LosSantosTalk.ini");
                enabled = c.GetValue("General", "Enabled", true);
                aiEnabled = c.GetValue("AI", "Enabled", false);
            }
            catch (Exception e) { Log("SETTINGS " + e.Message); }
            Tick += OnTick;
            KeyDown += OnKeyDown;
            KeyUp += OnKeyUp;
            Aborted += (s, e) => { Release(); Log("STOP"); };
            Log("START Los Santos Talk 2 bridge=" + aiEnabled);
        }

        private void Log(string text)
        {
            try { File.AppendAllText(log, DateTime.Now.ToString("s") + " " + text + Environment.NewLine); }
            catch { }
        }

        // =================================================================== keys
        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyData == (Keys.Control | Keys.Shift | Keys.M))
            {
                if (toggleHeld) return;
                toggleHeld = true;
                enabled = !enabled;
                if (!enabled) Release();
                Screen.ShowSubtitle(enabled ? "~g~Los Santos Talk enabled" : "~r~Los Santos Talk disabled", 3000);
            }
            else if (e.KeyData == (Keys.Control | Keys.Shift | Keys.N))
            {
                if (closeHeld) return;
                closeHeld = true;
                if (current != null) Show(profile, brain.Talk(currentKey, profile, "goodbye", Facts(Game.Player.Character)));
                Release();
            }
            else if (e.KeyData == (Keys.Control | Keys.Shift | Keys.B))
            {
                if (talkHeld) return;
                talkHeld = true;
                if (enabled && !chatting && pending == null) Converse();
            }
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.M) toggleHeld = false;
            if (e.KeyCode == Keys.N) closeHeld = false;
            if (e.KeyCode == Keys.B) talkHeld = false;
        }

        // =================================================================== loop
        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                Ped me = Game.Player.Character;
                if (me == null || !me.Exists()) return;
                int now = Game.GameTime;
                if (now >= nextShots) { nextShots = now + 500; TrackShots(me, now); }
                if (callAt > 0 && now >= callAt) PoliceCall();
                if (pending != null && pending.IsCompleted) BridgeAnswer();
                if (fighter != null) WatchFight(me, now);
                if (!enabled || chatting) return;

                // Gunfire or a gun pointed at them ends the conversation the hard way.
                if (current != null && current.Exists() && (me.IsShooting || Game.Player.TargetedEntity == current))
                {
                    current.Task.FleeFrom(me, 80f, -1);
                    Screen.ShowSubtitle("~b~" + profile.First + "~w~ runs away screaming.", 3000);
                    current = null;
                }
                if (now >= nextScan)
                {
                    nextScan = now + 500;
                    nearby = FindPed(me);
                    if (current != null && (!current.Exists() || current.IsDead || current.Position.DistanceTo(me.Position) > 8f)) Release();
                }
                if (pending != null) { Screen.ShowHelpTextThisFrame("~b~" + profile.First + "~w~ is thinking..."); return; }
                if (current != null)
                    Screen.ShowHelpTextThisFrame("~b~" + profile.Label + "~w~ (" + DialogueBrain.RoleName(profile.Role, profile.Female) + "): Ctrl+Shift+B talk / Ctrl+Shift+N leave");
                else if (nearby != null)
                    Screen.ShowHelpTextThisFrame("Ctrl+Shift+B: approach this person");
            }
            catch (Exception ex) { Log("TICK " + ex.GetBaseException().Message); }
        }

        private void TrackShots(Ped me, int now)
        {
            bool shots = me.IsShooting;
            if (!shots)
                foreach (Ped p in World.GetNearbyPeds(me, 90f))
                    if (p != null && p.Exists() && p.IsShooting) { shots = true; break; }
            if (!shots) return;
            lastShotsAt = now;
            lastShotsWhere = World.GetStreetName(me.Position);
        }

        private Ped FindPed(Ped me)
        {
            if (me.IsDead || me.IsInVehicle()) return null;
            Ped best = null;
            float bestScore = float.MaxValue;
            foreach (Ped p in World.GetNearbyPeds(me, 5.5f))
            {
                if (p == null || !p.Exists() || p.IsDead || !p.IsHuman || !p.IsOnScreen || p.IsInVehicle()) continue;
                Vector3 diff = p.Position - me.Position;
                float dist = diff.Length();
                if (dist < .7f) continue;
                float dot = Vector3.Dot(me.ForwardVector, diff) / dist;
                if (dot < .05f) continue;
                float score = dist - dot * .8f;
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        // =================================================================== conversation
        private void Converse()
        {
            Ped me = Game.Player.Character;
            Ped target = current != null && current.Exists() ? current : nearby;
            if (target == null || !target.Exists()) { Screen.ShowSubtitle("~y~Walk up to someone and look at them.", 3500); return; }
            Facts f = Facts(me);
            if (target != current)
            {
                current = target;
                currentKey = ((long)target.Handle << 32) ^ (uint)target.Model.Hash;
                profile = DialogueBrain.Profile(target.Handle, target.Gender == Gender.Female, RoleOf(target));
                Engage(target, me);
                Reply first = brain.Opening(currentKey, profile, f);
                Show(profile, first);
                Apply(first, me);
                return;
            }
            chatting = true;
            try
            {
                Engage(target, me);
                string input = Game.GetUserInput("");
                if (string.IsNullOrWhiteSpace(input)) return;
                input = DialogueBrain.Clean(input, 160);
                string previous = brain.GetTranscript(currentKey);
                f = Facts(me);
                Reply r = brain.Talk(currentKey, profile, input, f);
                Show(profile, r);
                Apply(r, me);
                if (aiEnabled && r.React == Reaction.None)
                {
                    // The network call runs in the background, never on the GTA thread.
                    NpcProfile who = profile;
                    string context = Summary(who, f);
                    int wanted = f.Wanted;
                    pendingFallback = r.Text;
                    pendingKey = currentKey;
                    pending = Task.Factory.StartNew(() => AskBridge(who.Label, context, input, previous, wanted));
                }
            }
            catch (Exception ex) { Log("TALK " + ex.GetBaseException().Message); }
            finally { chatting = false; }
        }

        // They stop, turn to you and keep looking at you while you talk.
        private static void Engage(Ped p, Ped me)
        {
            TaskSequence seq = new TaskSequence();
            seq.AddTask.TurnTo(me, 1000);
            seq.AddTask.StandStill(30000);
            seq.Close();
            p.Task.PerformSequence(seq);
            seq.Dispose();
            p.Task.LookAt(me, 30000);
        }

        private void Show(NpcProfile who, Reply r)
        {
            if (who == null || r == null || r.Text.Length == 0) return;
            Screen.ShowSubtitle("~b~" + who.First + "~w~ : " + r.Text, 9000);
            if (current != null && current.Exists() && !current.IsAnySpeechPlaying)
                try { current.PlayAmbientSpeech(r.Speech, SpeechModifier.Standard); } catch { }
        }

        private void Apply(Reply r, Ped me)
        {
            Ped p = current;
            if (p == null || !p.Exists()) return;
            switch (r.React)
            {
                case Reaction.WalkAway:
                    Release();
                    break;
                case Reaction.Flee:
                    p.Task.FleeFrom(me, 80f, -1);
                    current = null;
                    break;
                case Reaction.Fight:
                    p.Task.ClearLookAt();
                    // A street fight, not a killing: fists only, and he leaves once you are hurt (WatchFight).
                    Function.Call(Hash.SET_CURRENT_PED_WEAPON, p, (uint)WeaponHash.Unarmed, true);
                    Function.Call(Hash.SET_PED_CAN_SWITCH_WEAPON, p, false);
                    p.Task.Combat(me, (TaskCombatFlags)0, (TaskThreatResponseFlags)0);
                    fighter = p; fightUntil = Game.GameTime + 90000;
                    current = null;
                    Log("FIGHT " + profile.Label);
                    break;
                case Reaction.CallPolice:
                    p.Task.UseMobilePhone(8000);
                    caller = p; callAt = Game.GameTime + 8000;
                    current = null;
                    break;
                case Reaction.HandsUp:
                    p.Task.HandsUp(8000);
                    break;
                case Reaction.Arrest:
                    p.Task.AimGunAtEntity(me, 15000, false);
                    if (Game.Player.Wanted.WantedLevel < 1) { Game.Player.Wanted.SetWantedLevel(1, false); Game.Player.Wanted.ApplyWantedLevelChangeNow(false); }
                    current = null;
                    Log("ARREST by " + profile.Label);
                    break;
                case Reaction.GiveMoney:
                    Game.Player.Money += r.Money;
                    Screen.ShowSubtitle("~g~+" + r.Money + " $", 2500);
                    if (DialogueBrain.Normalize(r.Text).Contains("take everything"))
                    {
                        // Robbed at gunpoint: hands up, then runs and reports you.
                        p.Task.HandsUp(3000);
                        caller = p; callAt = Game.GameTime + 12000;
                        current = null;
                        Log("ROBBERY " + r.Money);
                    }
                    break;
                case Reaction.TakeMoney:
                    if (Game.Player.Money >= r.Money) { Game.Player.Money -= r.Money; Screen.ShowSubtitle("~r~-" + r.Money + " $", 2500); }
                    else Screen.ShowSubtitle("~y~You don't have " + r.Money + " $ on you.", 2500);
                    break;
            }
        }

        // The phone call gets through only if the caller is still standing.
        private void PoliceCall()
        {
            callAt = 0;
            if (caller == null || !caller.Exists() || caller.IsDead || caller.IsRagdoll) { caller = null; return; }
            caller.Task.FleeFrom(Game.Player.Character, 80f, -1);
            caller = null;
            if (Game.Player.Wanted.WantedLevel == 0)
            {
                Game.Player.Wanted.SetWantedLevel(1, false);
                Game.Player.Wanted.ApplyWantedLevelChangeNow(false);
                Screen.ShowSubtitle("~b~911~w~: someone just gave your description.", 4000);
            }
        }

        private void Release()
        {
            if (current != null && current.Exists() && current.IsAlive && !current.IsFleeing && !current.IsInCombat)
            {
                current.Task.ClearAll();
                current.Task.ClearLookAt();
                current.Task.Wander(current.Heading, false);
            }
            current = null;
        }

        // =================================================================== the real world
        private Facts Facts(Ped me)
        {
            var f = new Facts();
            f.Hour = GameClock.Hour;
            f.Minute = GameClock.Minute;
            f.Weather = WeatherLabel(World.Weather);
            f.Rain = Function.Call<float>(Hash.GET_RAIN_LEVEL) > .2f;
            f.Wanted = Game.Player.Wanted.WantedLevel;
            f.PlayerArmed = me.Weapons.Current != null && me.Weapons.Current.Hash != WeaponHash.Unarmed && Function.Call<bool>(Hash.IS_PED_ARMED, me, 6);
            f.PlayerHurt = me.Health < me.MaxHealth * .6f;
            f.InVehicle = me.IsInVehicle();
            Vector3 pos = me.Position;
            f.X = pos.X; f.Y = pos.Y;
            f.Fires = Function.Call<int>(Hash.GET_NUMBER_OF_FIRES_IN_RANGE, pos.X, pos.Y, pos.Z, 150f);
            foreach (Ped p in World.GetNearbyPeds(me, 120f))
            {
                if (p == null || !p.Exists()) continue;
                if (p.IsDead && p.IsHuman && p.Position.DistanceTo(pos) < 60f) f.Bodies++;
                else if (p.PedType == PedType.Cop) f.Cops++;
            }
            int now = Game.GameTime;
            f.ShotsAgoSec = now - lastShotsAt < 3600000 ? (now - lastShotsAt) / 1000 : -1;
            f.ShotsWhere = lastShotsWhere;
            f.Street = World.GetStreetName(pos);
            f.Zone = World.GetZoneLocalizedName(pos);
            f.StreetAt = (x, y) => World.GetStreetName(new Vector2(x, y));
            return f;
        }

        private static string WeatherLabel(Weather w)
        {
            switch (w)
            {
                case Weather.ExtraSunny: case Weather.Clear: return "bright sun";
                case Weather.Clouds: return "nuageux";
                case Weather.Smog: return "the usual smog";
                case Weather.Foggy: return "fog";
                case Weather.Overcast: return "overcast skies";
                case Weather.Raining: return "raining";
                case Weather.ThunderStorm: return "a thunderstorm";
                case Weather.Clearing: return "clearing up";
                case Weather.Snowing: case Weather.Blizzard: case Weather.Snowlight: return "snow, in Los Santos";
                default: return "weird weather";
            }
        }

        private static NpcRole RoleOf(Ped p)
        {
            if (roles == null)
            {
                roles = new Dictionary<int, NpcRole>();
                Add(NpcRole.Police, "s_m_y_cop_01", "s_f_y_cop_01", "s_m_y_sheriff_01", "s_f_y_sheriff_01", "s_m_y_hwaycop_01", "s_m_y_ranger_01", "s_m_y_swat_01");
                Add(NpcRole.Firefighter, "s_m_y_fireman_01");
                Add(NpcRole.Paramedic, "s_m_m_paramedic_01");
                Add(NpcRole.Shopkeeper, "s_f_y_shop_low", "s_f_y_shop_mid", "s_f_m_shop_high", "s_m_y_shop_mask", "mp_m_shopkeep_01");
                Add(NpcRole.Business, "a_m_y_business_01", "a_m_y_business_02", "a_m_y_business_03", "a_m_m_business_01", "a_f_y_business_01", "a_f_y_business_02", "a_f_y_business_03", "a_f_y_business_04", "a_f_m_business_02");
                Add(NpcRole.Worker, "s_m_y_construct_01", "s_m_y_construct_02", "s_m_m_gardener_01", "s_m_y_dockwork_01", "s_m_m_dockwork_01", "s_m_y_garbage", "s_m_m_lathandy_01");
                Add(NpcRole.Beach, "a_m_y_beach_01", "a_m_y_beach_02", "a_m_y_beach_03", "a_m_m_beach_01", "a_m_m_beach_02", "a_f_y_beach_01", "a_f_m_beach_01", "a_m_y_musclbeac_01", "a_m_y_musclbeac_02");
                Add(NpcRole.Homeless, "a_m_m_tramp_01", "a_m_o_tramp_01", "a_f_m_tramp_01", "a_m_m_trampbeac_01", "a_f_m_trampbeac_01");
                Add(NpcRole.Tourist, "a_m_m_tourist_01", "a_f_m_tourist_01", "a_f_y_tourist_01", "a_f_y_tourist_02");
            }
            NpcRole r;
            return roles.TryGetValue(p.Model.Hash, out r) ? r : NpcRole.Citizen;
        }

        private static void Add(NpcRole role, params string[] models)
        {
            foreach (string m in models) roles[new Model(m).Hash] = role;
        }

        // =================================================================== optional local AI bridge
        private static string Summary(NpcProfile who, Facts f)
        {
            return who.Label + ", " + DialogueBrain.RoleName(who.Role, who.Female) + ", mood " + who.Temper + "/100. It is " + f.Hour + ":" + f.Minute.ToString("00") +
                ", " + f.Weather + ", " + f.Street + " (" + f.Zone + "). Nearby cops " + f.Cops + ", fires " + f.Fires + ", bodies " + f.Bodies +
                (f.ShotsAgoSec >= 0 && f.ShotsAgoSec < 600 ? ", gunshots " + f.ShotsAgoSec + " s ago" : "") + (f.PlayerArmed ? ", the player is holding a weapon" : "");
        }

        private void BridgeAnswer()
        {
            string answer = pendingFallback;
            try
            {
                string result = pending.Result;
                if (!string.IsNullOrWhiteSpace(result)) { answer = DialogueBrain.Clean(result, 235); brain.ReplaceLatestAnswer(pendingKey, answer); }
            }
            catch (Exception ex) { Log("BRIDGE " + ex.GetBaseException().Message); }
            pending = null;
            if (profile != null) Screen.ShowSubtitle("~b~" + profile.First + "~w~ : " + answer, 12000);
        }

        // Loopback only: nothing leaves the machine.
        private static string AskBridge(string role, string context, string message, string previous, int wanted)
        {
            var serializer = new JavaScriptSerializer();
            byte[] body = Encoding.UTF8.GetBytes(serializer.Serialize(new { role = role, context = context, message = message, previous = previous, wanted = wanted }));
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(BridgeUrl);
            request.Method = "POST";
            request.ContentType = "application/json";
            request.Timeout = 6500;
            request.ReadWriteTimeout = 6500;
            request.Proxy = null;
            using (Stream stream = request.GetRequestStream()) stream.Write(body, 0, body.Length);
            using (var response = (HttpWebResponse)request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                var data = serializer.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
                object result;
                return data != null && data.TryGetValue("reply", out result) ? Convert.ToString(result) : "";
            }
        }
    }
}
