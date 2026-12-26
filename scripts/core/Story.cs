using System;
using System.Collections.Generic;
using System.Text.Json;
using Godot;

namespace AshenDepths;

/// <summary>
/// Story / quest / NPC / dialogue system (v5). State lives in <see cref="SaveData"/> so
/// everything is persisted; all content is data-driven from data/story.json.
/// </summary>
public static class Story
{
    public const int MaxFlags = 256;

    /// <summary>Test hook: when set, Story operates on this data instead of Game.I.Data.</summary>
    public static SaveData Override;

    public static SaveData Data => Override ?? Game.I?.Data;

    // ------------------------------------------------------------------ state helpers

    public static int Chapter => Data != null ? Math.Clamp(Data.Chapter, 1, 6) : 1;

    public static bool HasFlag(string id) => Data?.StoryFlags != null && Data.StoryFlags.Contains(id);
    public static void SetFlag(string id, bool on = true)
    {
        if (Data == null || string.IsNullOrEmpty(id)) return;
        Data.StoryFlags ??= new List<string>();
        bool has = Data.StoryFlags.Contains(id);
        if (on && !has) { if (Data.StoryFlags.Count < MaxFlags) Data.StoryFlags.Add(id); }
        else if (!on && has) Data.StoryFlags.Remove(id);
    }
    public static void SetFlagValue(string id, string value)
    {
        if (Data == null || string.IsNullOrEmpty(id)) return;
        string prefix = id + "=";
        Data.StoryFlags ??= new List<string>();
        Data.StoryFlags.RemoveAll(f => f != null && f.StartsWith(prefix, StringComparison.Ordinal));
        Data.StoryFlags.Add(prefix + (value ?? ""));
    }
    public static string FlagValue(string id)
    {
        if (Data?.StoryFlags == null || string.IsNullOrEmpty(id)) return null;
        string prefix = id + "=";
        foreach (var f in Data.StoryFlags)
            if (f != null && f.StartsWith(prefix, StringComparison.Ordinal)) return f.Substring(prefix.Length);
        return null;
    }

    public static QuestState GetQuestState(string id)
    {
        if (Data?.Quests == null || string.IsNullOrEmpty(id)) return null;
        Data.Quests.TryGetValue(id, out var st);
        return st;
    }

    public static bool IsQuestDone(string id) => GetQuestState(id)?.State == "done";
    public static bool IsQuestActive(string id) => GetQuestState(id)?.State == "active";

    public static bool ClassAllows(QuestDef q)
    {
        if (q == null) return false;
        if (string.IsNullOrEmpty(q.ClassReq)) return true;
        return Data != null && q.ClassReq == Data.ClassId;
    }

    /// <summary>Computes the live state of a quest: done | active | ready | available | locked.</summary>
    public static string QuestState(string id)
    {
        var q = DataRegistry.Quest(id);
        if (q == null || Data == null) return "locked";
        if (IsQuestDone(id)) return "done";
        if (IsQuestActive(id)) return IsReady(q) ? "ready" : "active";
        if (!ClassAllows(q)) return "locked";
        if (q.Chapter > 0 && Chapter < q.Chapter) return "locked";
        if (q.Requires != null)
            foreach (var r in q.Requires)
                if (!IsQuestDone(r)) return "locked";
        return "available";
    }

    public static bool IsReady(QuestDef q)
    {
        if (q == null || q.Objectives == null) return true;
        for (int i = 0; i < q.Objectives.Count; i++)
        {
            var od = q.Objectives[i];
            if (od == null) continue;
            if (ObjectiveProgress(q, i, od) < Math.Max(1, od.Count)) return false;
        }
        return true;
    }

    public static int ObjectiveProgress(QuestDef q, int index, ObjectiveDef od)
    {
        if (od == null || Data == null) return 0;
        int need = Math.Max(1, od.Count);
        switch (od.Type)
        {
            case "equip":
                return Math.Min(need, CountEquippedFor(od));
            case "skill":
                return Math.Min(need, BestSkillRankFor(od));
            case "level":
                return Math.Min(need, Data.Level);
            default:
                if (GetQuestState(q.Id)?.Progress != null && GetQuestState(q.Id).Progress.TryGetValue(index.ToString(), out int v))
                    return Math.Min(need, v);
                return 0;
        }
    }

    private static int CountEquippedFor(ObjectiveDef od)
    {
        if (Data == null) return 0;
        int n = 0;
        foreach (var it in Data.EquippedItems())
        {
            if (it == null) continue;
            if (!string.IsNullOrEmpty(od.SetId) && it.SetId != od.SetId) continue;
            if (!string.IsNullOrEmpty(od.Slot) && it.Slot != od.Slot) continue;
            if (!string.IsNullOrEmpty(od.Rarity))
            {
                int minR = od.Rarity == "unique" ? 3 : od.Rarity == "rare" ? 2 : od.Rarity == "magic" ? 1 : 0;
                if ((int)it.RarityEnum < minR) continue;
            }
            n++;
        }
        return n;
    }

    private static int BestSkillRankFor(ObjectiveDef od)
    {
        if (Data == null) return 0;
        int best = 0;
        foreach (var def in DataRegistry.ClassSkills(Data.ClassId))
        {
            if (def == null) continue;
            if (!string.IsNullOrEmpty(od.Target) && od.Target != "any_tree" && od.Target != "any" && def.Id != od.Target) continue;
            if (!string.IsNullOrEmpty(od.Tree))
            {
                bool match = false;
                foreach (var t in od.Tree.Split(','))
                    if (t.Trim() == def.Tree) { match = true; break; }
                if (!match) continue;
            }
            if (!string.IsNullOrEmpty(od.Target) && od.Target == "any_tree" && def.Kind != "active" && def.Kind != "summon") continue;
            best = Math.Max(best, Data.SkillLevel(def.Id));
        }
        return best;
    }

    // ------------------------------------------------------------------ events

    public static void OnNewGame()
    {
        if (Data == null) return;
        Data.Chapter = 1;
        Data.StoryFlags ??= new List<string>();
        Data.Quests ??= new Dictionary<string, QuestState>();
        Data.NpcTalks ??= new Dictionary<string, int>();
        Data.EndingSeen = false;
        Data.UnlockedEndless = false;
        // mq0 starts active so the intro dialogue can complete it via talk: moen
        if (!Data.Quests.ContainsKey("mq0")) Data.Quests["mq0"] = new QuestState { State = "active" };
    }

    public static void OnLoad()
    {
        if (Data == null) return;
        Data.StoryFlags ??= new List<string>();
        Data.Quests ??= new Dictionary<string, QuestState>();
        Data.NpcTalks ??= new Dictionary<string, int>();
        Tick();
    }

    public static void OnFloorEntered(int depth)
    {
        if (Data == null) return;
        // chapter intro narration once per chapter
        int ch = Chapter;
        string flag = "intro_ch" + ch;
        if (!HasFlag(flag))
        {
            SetFlag(flag);
            var cdef = DataRegistry.Chapter(ch);
            if (cdef != null && !string.IsNullOrEmpty(cdef.Intro) && Game.I?.Ui?.Hud != null)
                Game.I.Ui.Hud.AddMessage(cdef.Intro, new Color("#e8d8a8"));
        }
        Achievements.OnValue("depth", depth);
        Achievements.OnValue("chapter", Chapter);
        // depth objectives count as reached once the floor is entered
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            bool changed = false;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null || od.Type != "depth") continue;
                if (!int.TryParse(od.Target, out int needDepth)) continue;
                if (depth < needDepth) continue;
                if (SetProgress(q, i, Math.Max(1, od.Count))) changed = true;
            }
            if (changed) NotifyProgress(q);
        }
        Tick();
    }

    public static void OnEnemyKilled(Enemy e, bool elite, bool boss, string monsterId, int depth)
    {
        if (Data == null) return;
        string bossId = boss ? (string.IsNullOrEmpty(monsterId) ? e?.Def?.Id : monsterId) : null;
        bool changedAny = false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            bool changed = false;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null) continue;
                if (od.Type == "boss" && bossId != null)
                {
                    if (!string.IsNullOrEmpty(od.Target) && od.Target != bossId) continue;
                    if (od.MinDepth > 0 && depth < od.MinDepth) continue;
                    if (SetProgress(q, i, Math.Max(1, od.Count))) changed = true;
                }
                else if (od.Type == "kill")
                {
                    bool match;
                    switch (od.Target)
                    {
                        case "elite": match = elite; break;
                        case "boss": match = boss; break;
                        case "any":
                        case "":
                        case null: match = true; break;
                        default: match = monsterId == od.Target; break;
                    }
                    if (!match) continue;
                    if (AddProgress(q, i, 1, Math.Max(1, od.Count))) changed = true;
                }
            }
            if (changed) { changedAny = true; NotifyProgress(q); }
        }
        // Boss auto-complete is deferred until after the death dialogue closes
        // (see Level.HandleBossStory -> Story.Tick), so notifications follow the lines.
        if (changedAny && !boss) Tick();
        // achievements: kill counters (boss / elite / any)
        if (boss) Achievements.OnEvent("boss_kill", monsterId);
        if (elite) Achievements.OnEvent("elite_kill");
        if (!boss) Achievements.OnEvent("kill");
    }

    public static void OnCraft(string action)
    {
        if (Data == null) return;
        bool changed = false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null || od.Type != "craft") continue;
                if (AddProgress(q, i, 1, Math.Max(1, od.Count))) changed = true;
            }
        }
        if (changed) Tick();
        Achievements.OnEvent("craft", action);
    }

    public static void OnSocket(string gemId)
    {
        if (Data == null) return;
        bool changed = false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null || od.Type != "socket") continue;
                if (AddProgress(q, i, 1, Math.Max(1, od.Count))) changed = true;
            }
        }
        if (changed) Tick();
        Achievements.OnEvent("socket");
    }

    public static void OnRunewordCrafted(string runewordId)
    {
        if (Data == null || string.IsNullOrEmpty(runewordId)) return;
        Achievements.OnEvent("runeword");
        Achievements.OnEvent("runeword_all", runewordId);
    }

    public static void OnShopBuy(string shopNpc)
    {
        if (Data == null) return;
        Achievements.OnEvent("shop_buy");
        bool changed = false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null || od.Type != "shop_buy") continue;
                if (!string.IsNullOrEmpty(od.Target) && od.Target != shopNpc) continue;
                if (AddProgress(q, i, 1, Math.Max(1, od.Count))) changed = true;
            }
        }
        if (changed) Tick();
    }

    public static void OnEquipChanged()
    {
        Tick();
        Achievements.RefreshDerived();
    }

    public static void OnLevelUp(int level)
    {
        Tick();
        Achievements.OnValue("level", level);
    }

    public static void OnSkillChanged()
    {
        Tick();
        if (Data == null) return;
        foreach (var def in DataRegistry.ClassSkills(Data.ClassId))
            if (Data.SkillLevel(def.Id) >= 20) { Achievements.OnEvent("skill_max"); break; }
    }

    private static bool SetProgress(QuestDef q, int index, int value)
    {
        var st = GetQuestState(q.Id);
        if (st == null) return false;
        st.Progress ??= new Dictionary<string, int>();
        string key = index.ToString();
        int old = st.Progress.TryGetValue(key, out int v) ? v : 0;
        if (old >= value) return false;
        st.Progress[key] = value;
        return true;
    }

    private static bool AddProgress(QuestDef q, int index, int delta, int max)
    {
        var st = GetQuestState(q.Id);
        if (st == null) return false;
        st.Progress ??= new Dictionary<string, int>();
        string key = index.ToString();
        int old = st.Progress.TryGetValue(key, out int v) ? v : 0;
        int nv = Math.Min(max, old + delta);
        if (nv <= old) return false;
        st.Progress[key] = nv;
        return true;
    }

    private static void NotifyProgress(QuestDef q)
    {
        if (IsReady(q) && !HasFlag("notified_ready_" + q.Id))
        {
            SetFlag("notified_ready_" + q.Id);
            Game.I?.Notify($"目标达成：{q.Name}（{TurninName(q)}）", UiKit.Gold);
        }
    }

    private static string TurninName(QuestDef q)
    {
        var npc = DataRegistry.Npc(q.Turnin);
        return npc != null ? $"可交付：{npc.Name}" : "可交付";
    }

    /// <summary>Re-evaluates all active quests and auto-completes mainline boss quests.</summary>
    public static void Tick()
    {
        if (Data == null) return;
        var list = new List<QuestDef>(DataRegistry.StoryData.Quests ?? new List<QuestDef>());
        foreach (var q in list)
        {
            if (q == null || !IsQuestActive(q.Id)) continue;
            if (q.AutoComplete && q.Type == "main" && IsReady(q))
                CompleteQuest(q.Id, quiet: true);
        }
    }

    // ------------------------------------------------------------------ accept / complete

    public static bool AcceptQuest(string id)
    {
        if (Data == null) return false;
        var q = DataRegistry.Quest(id);
        if (q == null) return false;
        string state = QuestState(id);
        if (state != "available") return false;
        Data.Quests[id] = new QuestState { State = "active" };
        // depth objectives already satisfied count immediately
        if (q.Objectives != null)
        {
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od != null && od.Type == "depth" && int.TryParse(od.Target, out int needDepth) && Data.Depth >= needDepth)
                    SetProgress(q, i, Math.Max(1, od.Count));
            }
        }
        Game.I?.Notify($"接受任务：{q.Name}", UiKit.Gold);
        AudioManager.I?.PlaySfx("levelup", -12f, 0.04f);
        Game.I?.Ui?.Hud?.FlashQuest();
        Tick();
        return true;
    }

    public static bool CompleteQuest(string id, bool quiet = false)
    {
        if (Data == null) return false;
        var q = DataRegistry.Quest(id);
        if (q == null) return false;
        if (!IsQuestActive(id)) return false;
        if (!IsReady(q)) return false;
        Data.Quests[id] = new QuestState { State = "done" };
        if (!quiet)
        {
            Game.I?.Notify($"任务完成：{q.Name}", UiKit.Gold);
            AudioManager.I?.PlaySfx("levelup", -6f, 0.04f);
        }
        else
        {
            Game.I?.Notify($"任务完成：{q.Name}", UiKit.Gold);
        }
        Game.I?.Ui?.Hud?.FlashQuest();
        // advance chapter on mainline
        if (q.Type == "main" && q.Id.StartsWith("mq"))
        {
            int ch = 1;
            if (int.TryParse(q.Id.Substring(2), out int n)) ch = n + 1; // mq1->2 ... mq4->5
            if (q.Id == "mq5") ch = 6;
            if (ch > Data.Chapter && ch <= 6)
            {
                Data.Chapter = ch;
                var cdef = DataRegistry.Chapter(ch);
                if (cdef != null && !string.IsNullOrEmpty(cdef.Intro))
                    Game.I?.Notify(cdef.Intro, new Color("#e8d8a8"));
                if (ch == 6 && !Data.UnlockedEndless) Data.UnlockedEndless = true;
                // chapter achievements (e.g. reach chapter 3) must unlock on the quest that advances the chapter
                Achievements.OnValue("chapter", Data.Chapter);
            }
        }
        GrantReward(q.Rewards, q);
        Achievements.OnEvent("quest_done");
        if (q.Type == "main") Achievements.OnEvent("main_quest_done");
        return true;
    }

    // ------------------------------------------------------------------ rewards

    public static void GrantReward(RewardDef r, QuestDef q = null)
    {
        if (Data == null || r == null) return;
        if (r.Gold > 0)
        {
            Data.Gold += r.Gold;
            Game.I?.Notify($"金币 +{r.Gold}", UiKit.Gold);
            AudioManager.I?.PlaySfx("gold", -8f, 0.04f);
        }
        if (r.Embers > 0)
        {
            Data.Embers += r.Embers;
            Game.I?.Notify($"灰烬 +{r.Embers}", new Color("#ffb070"));
        }
        if (r.Potions > 0)
        {
            int canAdd = Math.Min(r.Potions, Math.Max(0, SaveData.MaxPotions - Data.Potions));
            int overflow = r.Potions - canAdd;
            Data.Potions += canAdd;
            if (canAdd > 0) Game.I?.Notify($"药水 +{canAdd}", UiKit.Gold);
            if (overflow > 0)
            {
                int gold = overflow * 20;
                Data.Gold += gold;
                Game.I?.Notify($"药水已满，折算为 {gold} 金币", UiKit.Muted);
            }
        }
        if (r.SkillPoints > 0)
        {
            Data.SkillPoints += r.SkillPoints;
            Game.I?.Notify($"技能点 +{r.SkillPoints}", UiKit.Green);
        }
        if (r.StatPoints > 0)
        {
            Data.StatPoints += r.StatPoints;
            Game.I?.Notify($"属性点 +{r.StatPoints}", UiKit.Green);
        }
        if (r.Xp > 0)
        {
            Game.I?.Notify($"经验 +{r.Xp}", UiKit.TextCol);
            var player = Override == null && Game.I?.Level != null && GodotObject.IsInstanceValid(Game.I.Level) ? Game.I.Level.Player : null;
            if (player != null && GodotObject.IsInstanceValid(player)) player.GainXp(r.Xp);
            else Data.Xp += r.Xp;
        }
        var rng = new Rng((int)(GD.Randi() & 0x7fffffff));
        float mf = Data.ComputeStats().MagicFind;
        if (r.Items != null)
        {
            foreach (var it in r.Items)
            {
                if (it == null) continue;
                int count = Math.Max(1, it.Count);
                for (int k = 0; k < count; k++)
                {
                    ItemInstance item = RollRewardItem(it, rng, mf);
                    if (item != null) GiveItem(item);
                }
            }
        }
        if (r.Uniques != null)
        {
            foreach (var uid in r.Uniques)
            {
                if (string.IsNullOrEmpty(uid) || !DataRegistry.UniqueMap.TryGetValue(uid, out var udef)) continue;
                var item = ItemGenerator.MakeUnique(udef, rng);
                if (item != null) GiveItem(item);
            }
        }
    }

    private static ItemInstance RollRewardItem(RewardItemDef it, Rng rng, float mf)
    {
        int depth = Data?.Depth ?? 1;
        int ilvl = it.Ilvl > 0 ? it.Ilvl : Math.Max(1, depth + it.DepthOffset);
        string cls = Data?.ClassId;
        if (it.Kind == "unique" && !string.IsNullOrEmpty(it.UniqueId))
        {
            if (DataRegistry.UniqueMap.TryGetValue(it.UniqueId, out var u)) return ItemGenerator.MakeUnique(u, rng);
        }
        if (it.Kind == "random_unique")
        {
            // random unique (non-class-restricted preferred; class-restricted filtered by RandomDrop)
            var cands = new List<UniqueDef>();
            foreach (var u in DataRegistry.Uniques)
            {
                if (u.ReqLevel > ilvl + 4) continue;
                if (DataRegistry.ClassAllows(u, cls)) cands.Add(u);
            }
            if (cands.Count == 0)
            {
                foreach (var u in DataRegistry.Uniques) if (u.ReqLevel <= ilvl + 4) cands.Add(u);
            }
            if (cands.Count > 0)
            {
                var ws = new List<float>();
                foreach (var u in cands) ws.Add(u.Weight <= 0f ? 1f : u.Weight);
                return ItemGenerator.MakeUnique(cands[rng.Weighted(ws)], rng);
            }
            return ItemGenerator.RandomDrop(ilvl, rng, mf, false, cls);
        }
        ItemRarity rarity = it.Rarity switch
        {
            "magic" => ItemRarity.Magic,
            "rare" => ItemRarity.Rare,
            "unique" => ItemRarity.Unique,
            _ => ItemRarity.Normal,
        };
        return ItemGenerator.Create(ItemGenerator.RandomBase(ilvl, rng), ilvl, rarity, rng);
    }

    public static void GiveItem(ItemInstance item)
    {
        if (item == null || Data == null) return;
        Codex.OnItemObtained(item);
        Game.I?.Notify($"获得：{item.DisplayName}（{item.BaseName}）", item.RarityColor);
        if (Data.Inventory.Count < SaveData.InventorySize)
        {
            Data.Inventory.Add(item);
            DropStats.OnItemObtained(item, "reward");
            return;
        }
        // Inventory full: the reward drops on the ground. Pickup.Collect records its drop stats
        // when it is actually collected, so do NOT count it here (would double-count).
        var level = Game.I?.Level;
        if (level != null && GodotObject.IsInstanceValid(level) && level.Player != null && GodotObject.IsInstanceValid(level.Player))
        {
            level.DropItem(level.Player.Position, item);
            Game.I.Notify("背包已满，奖励已掉落在脚边", UiKit.Red);
        }
        else
        {
            Game.I.Notify("背包已满，奖励物品丢失", UiKit.Red);
        }
    }

    // ------------------------------------------------------------------ conditions / actions

    /// <summary>Evaluates a `when` JSON condition object (all fields ANDed). Empty/null => true.</summary>
    public static bool EvalWhen(JsonElement when, string npcId = null)
    {
        if (when.ValueKind == JsonValueKind.Undefined || when.ValueKind == JsonValueKind.Null) return true;
        if (when.ValueKind != JsonValueKind.Object) return true;
        if (Data == null) return false;

        if (when.TryGetProperty("quest", out var qe) && qe.ValueKind == JsonValueKind.Object)
        {
            string state = qe.TryGetProperty("state", out var se) ? se.GetString() : null;
            if (qe.TryGetProperty("any", out var ae) && ae.ValueKind == JsonValueKind.True)
            {
                bool found = false;
                foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
                {
                    if (q == null) continue;
                    if (!string.IsNullOrEmpty(npcId) && q.Giver != npcId && q.Turnin != npcId) continue;
                    if (!string.IsNullOrEmpty(state) && QuestState(q.Id) != state) continue;
                    found = true;
                    break;
                }
                if (!found) return false;
            }
            else if (qe.TryGetProperty("id", out var ie))
            {
                string id = ie.GetString();
                if (!string.IsNullOrEmpty(state) && QuestState(id) != state) return false;
            }
        }
        if (when.TryGetProperty("flag", out var fe))
        {
            if (fe.ValueKind == JsonValueKind.String)
            {
                if (!HasFlag(fe.GetString())) return false;
            }
            else if (fe.ValueKind == JsonValueKind.Object)
            {
                string fid = fe.TryGetProperty("id", out var fie) ? fie.GetString() : null;
                bool not = fe.TryGetProperty("not", out var ne) && ne.ValueKind == JsonValueKind.True;
                bool has = HasFlag(fid);
                if (not ? has : !has) return false;
            }
        }
        if (when.TryGetProperty("chapter", out var ce) && ce.ValueKind == JsonValueKind.Object)
        {
            int ch = Chapter;
            if (ce.TryGetProperty("min", out var mn) && mn.ValueKind == JsonValueKind.Number && ch < mn.GetInt32()) return false;
            if (ce.TryGetProperty("max", out var mx) && mx.ValueKind == JsonValueKind.Number && ch > mx.GetInt32()) return false;
        }
        if (when.TryGetProperty("class", out var cle))
        {
            bool ok = false;
            if (cle.ValueKind == JsonValueKind.String) ok = Data.ClassId == cle.GetString();
            else if (cle.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in cle.EnumerateArray())
                    if (el.GetString() == Data.ClassId) { ok = true; break; }
            }
            if (!ok) return false;
        }
        if (when.TryGetProperty("depth", out var de) && de.ValueKind == JsonValueKind.Object)
        {
            if (de.TryGetProperty("min", out var mn) && mn.ValueKind == JsonValueKind.Number && Data.Depth < mn.GetInt32()) return false;
            if (de.TryGetProperty("max", out var mx) && mx.ValueKind == JsonValueKind.Number && Data.Depth > mx.GetInt32()) return false;
        }
        if (when.TryGetProperty("level", out var le) && le.ValueKind == JsonValueKind.Object)
        {
            if (le.TryGetProperty("min", out var mn) && mn.ValueKind == JsonValueKind.Number && Data.Level < mn.GetInt32()) return false;
        }
        if (when.TryGetProperty("item", out var ite) && ite.ValueKind == JsonValueKind.Object)
        {
            bool has = false;
            if (ite.TryGetProperty("uniqueId", out var ue))
            {
                string uid = ue.GetString();
                foreach (var it in Data.EquippedItems())
                    if (it != null && it.UniqueId == uid) { has = true; break; }
                if (!has && Data.Inventory != null)
                    foreach (var it in Data.Inventory)
                        if (it != null && it.UniqueId == uid) { has = true; break; }
            }
            else
            {
                string slot = ite.TryGetProperty("slot", out var se) ? se.GetString() : null;
                string rarity = ite.TryGetProperty("rarity", out var re) ? re.GetString() : null;
                int need = ite.TryGetProperty("count", out var ne) && ne.ValueKind == JsonValueKind.Number ? ne.GetInt32() : 1;
                int n = 0;
                foreach (var it in Data.EquippedItems())
                {
                    if (it == null) continue;
                    if (!string.IsNullOrEmpty(slot) && it.Slot != slot) continue;
                    if (!string.IsNullOrEmpty(rarity) && it.Rarity != rarity) continue;
                    n++;
                }
                has = n >= need;
            }
            if (!has) return false;
        }
        return true;
    }

    /// <summary>Executes a list of dialogue actions. Returns a control hint (null / "close" / "shop" / "craft" / "ending").</summary>
    public static string RunActions(List<DialogueActionDef> actions, Npc npc = null)
    {
        if (actions == null) return null;
        string control = null;
        foreach (var a in actions)
        {
            if (a == null || string.IsNullOrEmpty(a.Type)) continue;
            switch (a.Type)
            {
                case "accept_quest":
                    AcceptQuest(a.Id);
                    break;
                case "complete_quest":
                    CompleteQuest(a.Id);
                    break;
                case "set_flag":
                    if (!string.IsNullOrEmpty(a.Value)) SetFlagValue(a.Id, a.Value);
                    else SetFlag(a.Id);
                    break;
                case "open_shop":
                    control = "shop:" + (string.IsNullOrEmpty(a.Npc) ? (npc != null ? npc.Id : "") : a.Npc);
                    break;
                case "open_craft":
                    control = "craft";
                    break;
                case "start_ending":
                    StartEnding();
                    control = "ending";
                    break;
            }
        }
        return control;
    }

    public static void StartEnding()
    {
        if (Data == null) return;
        Data.EndingSeen = true;
        Data.UnlockedEndless = true;
        if (Data.Chapter < 6) Data.Chapter = 6;
        if (!IsQuestDone("mq5"))
        {
            // complete mq5 (grant reward + chapter 6). When mq5 was active & ready route through
            // CompleteQuest so quest hooks / chapter achievements stay consistent; otherwise the
            // ending itself completes it directly (but still fires the quest hooks).
            bool completed = IsQuestActive("mq5") && CompleteQuest("mq5", quiet: true);
            if (!completed)
            {
                if (Data.Quests.TryGetValue("mq5", out var st) && st != null) st.State = "done";
                else Data.Quests["mq5"] = new QuestState { State = "done" };
                var q5 = DataRegistry.Quest("mq5");
                if (q5 != null) GrantReward(q5.Rewards, q5);
                Achievements.OnEvent("quest_done");
                Achievements.OnEvent("main_quest_done");
            }
        }
        SetFlag("ending_seen");
        if (Data.Chapter < 6) Data.Chapter = 6;
        // achievement: 灰烬已冷 (达成真结局) — was never fired, so the reward was unreachable
        Achievements.OnFlag("ending");
        OnFinalBossCleared();
    }

    /// <summary>
    /// Final boss cleared on the current difficulty: fires the difficulty_clear achievement hook
    /// and unlocks the next difficulty tier. Also used when re-clearing depth 15 on a higher
    /// difficulty (the ending itself already played, but the unlock must still happen).
    /// </summary>
    public static void OnFinalBossCleared()
    {
        if (Data == null) return;
        string curDiff = string.IsNullOrEmpty(Data.Difficulty) ? "normal" : Data.Difficulty;
        Achievements.OnEvent("difficulty_clear", curDiff);
        Difficulty.MarkCleared();
    }

    // ------------------------------------------------------------------ NPC selection

    /// <summary>
    /// Picks up to 2 NPC ids for the floor: main slot (100%) and optional wanderer.
    /// Deterministic per floor seed (Seed * 31 + Depth * 7 + 17).
    /// </summary>
    public static List<string> NpcsForFloor(int depth, string classId, int seed)
    {
        var result = new List<string>();
        var rules = DataRegistry.StoryData.SpawnRules;
        if (rules == null || rules.Count == 0) return result;
        int ch = Chapter;
        SpawnRuleDef rule = null;
        foreach (var r in rules)
            if (r != null && ch >= r.ChapterMin && ch <= r.ChapterMax) { rule = r; break; }
        if (rule == null) rule = rules[rules.Count - 1];

        string Resolve(string id)
        {
            if (id == "@class")
            {
                if (classId == "mage") return "ithelryn";
                if (classId == "hunter") return "cass";
                return null;
            }
            return id;
        }
        string mainId = Resolve(rule.Main);
        if (CanSpawn(mainId, depth, classId)) result.Add(mainId);
        var rng = new Rng(seed * 31 + depth * 7 + 17);
        if (rule.Wander != null)
        {
            foreach (var w in rule.Wander)
            {
                if (w == null) continue;
                if (depth < w.MinDepth) continue;
                string wid = Resolve(w.Npc);
                if (string.IsNullOrEmpty(wid) || result.Contains(wid)) continue;
                if (!CanSpawn(wid, depth, classId)) continue;
                if (rng.Chance(Mathf.Clamp(w.Chance, 0f, 1f)))
                {
                    result.Add(wid);
                    break;
                }
            }
        }
        return result;
    }

    public static bool CanSpawn(string npcId, int depth, string classId)
    {
        var npc = DataRegistry.Npc(npcId);
        if (npc == null) return false;
        if (depth < npc.DepthMin) return false;
        if (npc.DepthMax > 0 && depth > npc.DepthMax) return false;
        if (npc.Classes != null && npc.Classes.Length > 0)
        {
            bool ok = false;
            foreach (var c in npc.Classes) if (c == classId) { ok = true; break; }
            if (!ok) return false;
        }
        return true;
    }

    /// <summary>Whether the NPC has any quest currently available to offer (for the ! marker).</summary>
    public static bool HasOffer(Npc npc) => HasOffer(npc?.Id);
    public static bool HasOffer(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null) continue;
            if (q.Type == "main") continue; // mainline offers are driven by the greeting chain
            if (q.Giver != npcId) continue;
            if (QuestState(q.Id) == "available") return true;
        }
        return false;
    }

    public static bool HasTurnin(Npc npc) => HasTurnin(npc?.Id);
    public static bool HasTurnin(string npcId)
    {
        if (string.IsNullOrEmpty(npcId)) return false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Turnin != npcId) continue;
            if (QuestState(q.Id) == "ready") return true;
        }
        return false;
    }

    /// <summary>Resolves the greeting entry node for an NPC from its greeting list.</summary>
    public static string ResolveGreeting(NpcDef npc)
    {
        if (npc?.Greeting == null || npc.Greeting.Count == 0) return null;
        foreach (var g in npc.Greeting)
        {
            if (g == null || string.IsNullOrEmpty(g.Node)) continue;
            if (EvalWhen(g.When, npc.Id)) return g.Node;
        }
        return null;
    }

    public static void OnDialogueClosed(string npcId)
    {
        if (Data == null || string.IsNullOrEmpty(npcId)) return;
        Data.NpcTalks ??= new Dictionary<string, int>();
        Data.NpcTalks[npcId] = Math.Min(999, (Data.NpcTalks.TryGetValue(npcId, out int c) ? c : 0) + 1);
        Achievements.OnEvent("npc_talk");
        // talk objectives: talking to the target NPC completes the objective
        bool changed = false;
        foreach (var q in DataRegistry.StoryData.Quests ?? new List<QuestDef>())
        {
            if (q == null || q.Objectives == null || !IsQuestActive(q.Id)) continue;
            for (int i = 0; i < q.Objectives.Count; i++)
            {
                var od = q.Objectives[i];
                if (od == null || od.Type != "talk") continue;
                if (!string.IsNullOrEmpty(od.Target) && od.Target != npcId) continue;
                if (SetProgress(q, i, Math.Max(1, od.Count))) changed = true;
            }
        }
        if (changed) Tick();
    }
}
