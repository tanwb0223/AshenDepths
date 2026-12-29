using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Monster actor with data-driven stats and FSM AI (melee / ranged / erratic / boss).</summary>
public partial class Enemy : Node2D
{
    public Level Level;
    public MonsterDef Def;
    public int Mlvl;
    public bool Elite, IsBoss;
    /// <summary>World region this monster belongs to (open world); equals its spawn depth.</summary>
    public int RegionDepth;
    /// <summary>Index into the generating region's spawn list, for persistent kill tracking (-1 for dynamic spawns).</summary>
    public int SpawnIndex = -1;
    /// <summary>Index of this guard in a region's trial shrine encounter (-1 for normal monsters).</summary>
    public int TrialGuardIndex = -1;
    /// <summary>Index of this guard in a region's vow stele encounter (-1 for normal monsters).</summary>
    public int SteleGuardIndex = -1;
    /// <summary>True for a region's bounty champion (data/encounters.json).</summary>
    public bool IsBounty;
    /// <summary>Bounty definition id of this champion (empty for normal monsters).</summary>
    public string BountyId = "";
    public float Hp, MaxHp;
    public float Radius;
    public bool Dead;
    public bool Aggro;
    public bool Hovered;
    public string DisplayName;
    public Color NameColor = UiKit.TextCol;
    public float XpValue;

    // derived combat stats
    private float _dmgMin, _dmgMax, _defense, _speed, _attackRange, _attackCd, _aggroRange;
    private readonly float[] _resist = new float[Combat.TypeCount];
    private int _eliteKind = -1;
    private Color _baseTint = Colors.White;

    /// <summary>防御值（暗黑2 Defense）：决定玩家物理攻击的命中率。</summary>
    public float Defense => _defense;
    /// <summary>Minimum attack damage after depth/difficulty/elite scaling (for tests & UI).</summary>
    public float DmgMinTest => _dmgMin;

    /// <summary>怪物攻击准确率（简化自动生成）：随层数成长，精英额外加成。</summary>
    public float AttackRating => 25f + Mlvl * 12f + (Elite ? 25f : 0f);

    // status effects
    private float _burnTime, _burnDps, _burnTick;
    private float _poisonTime, _poisonDps, _poisonTick;
    private float _chillTime;
    private float _stunTime, _fearTime, _slowTime;
    private float _weakenTime, _weakenPct;
    private Player _lastAttacker;

    // timers / state
    private float _cdTimer, _barTimer, _flash, _deadTimer;
    private string _state = "idle";
    private float _stateTime;
    private bool _hitDone;
    private float _repathTimer;
    private List<Vector2> _path;
    private int _pathIdx;
    private Vector2 _knock;
    private Vector2 _facing = Vector2.Down;
    private bool _flip;
    private float _wobble;
    private string _anim = "idle";
    private float _animTime;
    private int _frame = -1, _row = -1;
    private bool _movedThisFrame;

    private Sprite2D _sprite, _shadow;
    private ShaderMaterial _flashMat;
    private DrawNode _bar;
    private bool _barVisible;
    private ActorMeta _meta;
    private int _cell;
    private int _texCell;

    private int _bossPhase;
    private float _bossVolleyTimer;

    private static float R(Dictionary<string, float> d, string k) => d != null && d.TryGetValue(k, out float v) ? v : 0f;

    private float CurSpeed => _speed * (_chillTime > 0f ? 0.65f : 1f) * (_slowTime > 0f ? 0.6f : 1f);

    private float Weakened(float amount) => _weakenTime > 0f ? amount * (1f - Mathf.Clamp(_weakenPct, 0f, 80f) / 100f) : amount;

    // ------------------------------------------------------------------ init

    /// <summary>
    /// Endless-depth scaling factor (floors &gt; 15). Deep floors ramp monster HP, damage,
    /// defence, resist and XP progressively so the post-story loop stays challenging,
    /// balanced against milestone rewards and higher magic-find drops.
    /// </summary>
    public static float EndlessFactor(int depth, float perLevel) =>
        1f + Mathf.Max(0, depth - 15) * perLevel;

    public void Init(MonsterDef def, int depth, bool elite, Rng rng)
    {
        Def = def;
        Mlvl = depth;
        Elite = elite;
        IsBoss = def.Boss;
        var diff = Difficulty.Current;
        // In the open world each region has its own environment modifier; use the modifier of
        // the region this monster belongs to (depth) instead of the player's active region.
        var fm = Level?.ModifierForRegion(depth);
        float endlessHp = EndlessFactor(depth, 0.08f);
        float endlessDmg = EndlessFactor(depth, 0.055f);
        float endlessXp = EndlessFactor(depth, 0.05f);
        float hpMul = (1f + 0.25f * (depth - 1)) * endlessHp * (diff?.MonsterHp ?? 1f) * (fm?.MonsterHpMul ?? 1f);
        float dmgMul = (1f + 0.17f * (depth - 1)) * endlessDmg * (diff?.MonsterDmg ?? 1f) * (fm?.MonsterDmgMul ?? 1f);
        float xpMul = (1f + 0.28f * (depth - 1)) * endlessXp * (diff?.MonsterXp ?? 1f) * (fm?.XpMul ?? 1f);
        MaxHp = Mathf.Round(def.Hp * hpMul);
        _dmgMin = def.DmgMin * dmgMul;
        _dmgMax = def.DmgMax * dmgMul;
        _defense = def.Armor * EndlessFactor(depth, 0.04f) * (diff?.MonsterDefense ?? 1f) * (fm?.MonsterArmorMul ?? 1f);
        float endlessRes = Mathf.Min(0.30f, Mathf.Max(0, depth - 15) * 0.006f);
        _resist[0] = Difficulty.ResValue(diff, R(def.Resist, "physical")) + endlessRes;
        _resist[1] = Difficulty.ResValue(diff, R(def.Resist, "fire")) + endlessRes;
        _resist[2] = Difficulty.ResValue(diff, R(def.Resist, "cold")) + endlessRes;
        _resist[3] = Difficulty.ResValue(diff, R(def.Resist, "lightning")) + endlessRes;
        _resist[4] = Difficulty.ResValue(diff, R(def.Resist, "poison")) + endlessRes;
        _resist[5] = Difficulty.ResValue(diff, R(def.Resist, "magic")) + endlessRes;
        // elites / bosses get extra difficulty scaling
        if (elite)
        {
            MaxHp = Mathf.Round(MaxHp * (diff?.EliteHp ?? 1f));
            _dmgMin *= diff?.EliteDmg ?? 1f;
            _dmgMax *= diff?.EliteDmg ?? 1f;
        }
        if (def.Boss)
        {
            MaxHp = Mathf.Round(MaxHp * (diff?.BossHp ?? 1f));
            _dmgMin *= diff?.BossDmg ?? 1f;
            _dmgMax *= diff?.BossDmg ?? 1f;
        }
        _speed = def.Speed * (fm?.MonsterSpeedMul ?? 1f);
        Radius = 7f * def.Size;
        _attackRange = def.AttackRange;
        _attackCd = def.AttackCd / Mathf.Max(0.5f, fm?.MonsterSpeedMul ?? 1f);
        _aggroRange = def.Aggro;
        XpValue = def.Xp * xpMul;

        if (elite)
        {
            // base elite multipliers
            MaxHp *= 3f;
            _dmgMin *= 1.5f;
            _dmgMax *= 1.5f;
            _defense += 12f;
            _speed *= 1.08f;
            _attackCd *= 0.9f;
            XpValue *= 3f;

            int idx = rng.Next(DataRegistry.Names.ElitePrefixes.Length);
            DisplayName = DataRegistry.Names.ElitePrefixes[idx] + def.Name;
            NameColor = Color.FromHtml(DataRegistry.Names.EliteColors[idx % DataRegistry.Names.EliteColors.Length]);
            // Resolve the elite behaviour by stable id instead of array position, so reordering
            // elitePrefixes in data/names.json cannot silently change what an elite does.
            string eliteId = DataRegistry.Names.EliteIds != null && idx < DataRegistry.Names.EliteIds.Length
                ? DataRegistry.Names.EliteIds[idx]
                : DataRegistry.Names.ElitePrefixes[idx];
            _eliteKind = eliteId switch
            {
                "frenzied" => 0,
                "sturdy" => 1,
                "venomous" => 2,
                "blazing" => 3,
                "swift" => 4,
                "ancient" => 5,
                "arcane" => 6,
                "vampiric" => 7,
                "frostbound" => 8,
                "thundering" => 9,
                "colossal" => 10,
                "gilded" => 11,
                _ => -1,
            };
            switch (_eliteKind)
            {
                case 0: // 狂暴的
                    _dmgMin *= 1.25f;
                    _dmgMax *= 1.25f;
                    break;
                case 1: // 坚硬的
                    _defense += 40f;
                    MaxHp *= 1.2f;
                    break;
                case 2: // 剧毒的：攻击附加中毒
                    break;
                case 3: // 炽热的：攻击转为火焰并附加灼烧
                    break;
                case 4: // 迅捷的
                    _speed *= 1.2f;
                    _attackCd *= 0.85f;
                    break;
                case 5: // 古老的
                    MaxHp *= 1.5f;
                    XpValue *= 1.3f;
                    break;
                case 6: // 奥术的：攻击转为魔法伤害并具魔法抗性
                    _resist[(int)DamageType.Magic] = Mathf.Max(_resist[(int)DamageType.Magic], 50f);
                    break;
                case 7: // 吸血的：攻击回复自身生命
                    _speed *= 1.05f;
                    break;
                case 8: // 霜缚的：攻击转为冰霜并附加冰冷
                    _resist[(int)DamageType.Cold] = Mathf.Max(_resist[(int)DamageType.Cold], 50f);
                    break;
                case 9: // 雷鸣的：攻击附带额外闪电伤害
                    _speed *= 1.05f;
                    _resist[(int)DamageType.Lightning] = Mathf.Max(_resist[(int)DamageType.Lightning], 40f);
                    break;
                case 10: // 巨像的：高生命高防御且免疫击退
                    MaxHp *= 1.3f;
                    _defense += 25f;
                    break;
                case 11: // 镀金的：更脆更快但掉落丰厚
                    MaxHp *= 0.85f;
                    _speed *= 1.1f;
                    break;
            }
        }
        else if (IsBoss)
        {
            DisplayName = def.Name;
            NameColor = new Color("#ff9a3c");
        }
        else
        {
            DisplayName = def.Name;
            NameColor = UiKit.TextCol;
        }
        MaxHp = Mathf.Round(MaxHp);
        Hp = MaxHp;
        XpValue = Mathf.Round(XpValue);
    }

    public override void _Ready()
    {
        _meta = DataRegistry.Actors[Def.Sprite];
        _cell = _meta.Cell;
        _texCell = _cell * 2;
        var sheet = UiKit.Tex($"actors/{Def.Sprite}.png");
        _shadow = new Sprite2D
        {
            Texture = UiKit.Tex("fx/shadow.png"),
            Scale = new Vector2(0.85f + Def.Size * 0.25f, 0.85f + Def.Size * 0.2f),
        };
        AddChild(_shadow);
        _sprite = new Sprite2D
        {
            Texture = sheet,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, _texCell, _texCell),
            Offset = new Vector2(0, -(_texCell / 2f - 4f)),
            Scale = Vector2.One * (Elite ? 1.1f : 1f) * 0.5f,
        };
        _flashMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/flash.gdshader") };
        _sprite.Material = _flashMat;
        _baseTint = Elite ? new Color(1.07f, 1.0f, 0.97f) : Colors.White;
        if (!string.IsNullOrEmpty(Def.Tint))
        {
            var tc = Color.FromHtml(Def.Tint);
            _baseTint = new Color(_baseTint.R * tc.R, _baseTint.G * tc.G, _baseTint.B * tc.B, 1f);
        }
        _sprite.Modulate = _baseTint;
        AddChild(_sprite);
        _bar = new DrawNode { OnDraw = DrawBar, ZIndex = 5 };
        AddChild(_bar);
        Codex.OnMonsterEncountered(Def.Id);
    }

    private void DrawBar(DrawNode d)
    {
        if (!_barVisible || IsBoss) return;
        float w = Mathf.Clamp(20f + Def.Size * 9f, 20f, 42f);
        float y = -(_cell - 4) * (Elite ? 1.1f : 1f) - 2f;
        float x = -w / 2f;
        d.DrawRect(new Rect2(x - 1, y - 1, w + 2, 6), new Color(0.04f, 0.03f, 0.06f, 0.9f));
        d.DrawRect(new Rect2(x, y, w, 4), new Color(0.2f, 0.08f, 0.1f, 1f));
        float frac = Mathf.Clamp(Hp / MaxHp, 0f, 1f);
        Color c = Elite ? new Color("#ff9a3c") : new Color("#d83a3a");
        d.DrawRect(new Rect2(x, y, w * frac, 4), c);
        d.DrawRect(new Rect2(x, y, w * frac, 1), new Color(1f, 1f, 1f, 0.25f));
    }

    // ------------------------------------------------------------------ update

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Dead)
        {
            _deadTimer += dt;
            if (_deadTimer > 0.12f)
            {
                float a = Mathf.Clamp(1f - (_deadTimer - 0.12f) / 0.42f, 0f, 1f);
                Modulate = new Color(1f, 1f, 1f, a);
            }
            if (_deadTimer > 0.58f) QueueFree();
            return;
        }
        if (_flash > 0f)
        {
            _flash = Mathf.Max(0f, _flash - dt * 6f);
            _flashMat.SetShaderParameter("flash", _flash);
        }
        _cdTimer = Mathf.Max(0f, _cdTimer - dt);
        _barTimer = Mathf.Max(0f, _barTimer - dt);

        if (UpdateStatus(dt)) return;

        if (_knock.LengthSquared() > 1f)
        {
            Vector2 np = Position + _knock * dt;
            if (!Level.Map.IsBlockedAt(np, Radius * 0.8f)) Position = np;
            _knock *= Mathf.Exp(-12f * dt);
        }

        var player = Level.Player;
        if (player == null || !IsInstanceValid(player)) return;
        bool playerDead = player.Dead;

        if (!Aggro && !playerDead && Position.DistanceTo(player.Position) <= _aggroRange)
        {
            Aggro = true;
            if (IsBoss)
            {
                AudioManager.I?.PlaySfx("boss_roar", -2f);
                Game.I.Notify($"{DisplayName}苏醒了！", new Color("#ff9a3c"));
            }
        }
        if (playerDead && !IsBoss)
        {
            Aggro = false;
            _state = "idle";
        }
        _stateTime += dt;
        _movedThisFrame = false;

        if (_stunTime > 0f)
        {
            _stunTime -= dt;
            UpdateVisual(dt);
            return;
        }
        if (_fearTime > 0f)
        {
            _fearTime -= dt;
            Vector2 away = Position - player.Position;
            if (away.LengthSquared() > 0.01f)
            {
                away = away.Normalized();
                MoveDirect(away * CurSpeed * dt);
                _facing = away;
            }
            UpdateVisual(dt);
            return;
        }

        if (IsBoss) UpdateBoss(dt, player);
        else if (Def.Ai == "ranged" || Def.Ranged) UpdateRanged(dt, player);
        else if (Def.Ai == "erratic") UpdateErratic(dt, player);
        else UpdateMelee(dt, player);

        UpdateVisual(dt);
    }

    /// <summary>Damage over time &amp; chill. Returns true if the enemy died.</summary>
    private bool UpdateStatus(float dt)
    {
        if (_chillTime > 0f) _chillTime -= dt;
        // slow / weaken timers must tick down too, otherwise a single ApplySlow/ApplyWeaken lasts forever
        if (_slowTime > 0f) _slowTime = Mathf.Max(0f, _slowTime - dt);
        if (_weakenTime > 0f)
        {
            _weakenTime = Mathf.Max(0f, _weakenTime - dt);
            if (_weakenTime <= 0f) _weakenPct = 0f;
        }
        if (_burnTime > 0f)
        {
            _burnTime -= dt;
            _burnTick -= dt;
            if (_burnTick <= 0f)
            {
                _burnTick = 0.5f;
                float dmg = Mathf.Max(1f, Mathf.Round(_burnDps * 0.5f));
                Hp -= dmg;
                _barTimer = 2f;
                Level.FloatingText(Position + new Vector2(0, -_cell * 0.55f), $"{dmg:0}", new Color("#ff9a3c"), 12);
                Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 2, new Color("#ff7a20"), 10f, 40f, 0.35f, 2f, -80f);
                if (Hp <= 0f)
                {
                    Hp = 0f;
                    Die(_lastAttacker);
                    return true;
                }
            }
        }
        else _burnTick = 0.5f;
        if (_poisonTime > 0f)
        {
            _poisonTime -= dt;
            _poisonTick -= dt;
            if (_poisonTick <= 0f)
            {
                _poisonTick = 0.6f;
                float dmg = Mathf.Max(1f, Mathf.Round(_poisonDps * 0.6f));
                Hp -= dmg;
                _barTimer = 2f;
                Level.FloatingText(Position + new Vector2(0, -_cell * 0.55f), $"{dmg:0}", new Color("#9ae05a"), 12);
                Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 2, new Color("#7ac74f"), 8f, 30f, 0.4f, 2f, -40f);
                if (Hp <= 0f)
                {
                    Hp = 0f;
                    Die(_lastAttacker);
                    return true;
                }
            }
        }
        else _poisonTick = 0.6f;
        return false;
    }

    private void UpdateMelee(float dt, Player player)
    {
        float dist = Position.DistanceTo(player.Position);
        if (_state == "attack")
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (!_hitDone && _stateTime >= 0.28f)
            {
                _hitDone = true;
                if (Position.DistanceTo(player.Position) - 8f <= _attackRange + Radius + 14f)
                    HitPlayer(player, 1f);
            }
            if (_stateTime >= 0.5f)
            {
                _state = "chase";
                _stateTime = 0f;
                _cdTimer = _attackCd;
            }
            return;
        }
        if (!Aggro || player.Dead)
        {
            _state = "idle";
            return;
        }
        if (dist - 8f <= _attackRange + Radius + 4f)
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (_cdTimer <= 0f) StartAttack();
            return;
        }
        MoveToward(player.Position, dt, 0.35f);
    }

    private void UpdateRanged(float dt, Player player)
    {
        float dist = Position.DistanceTo(player.Position);
        if (_state == "attack")
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (!_hitDone && _stateTime >= 0.4f)
            {
                _hitDone = true;
                FireProjectile(player);
            }
            if (_stateTime >= 0.62f)
            {
                _state = "chase";
                _stateTime = 0f;
                _cdTimer = _attackCd;
            }
            return;
        }
        if (!Aggro || player.Dead)
        {
            _state = "idle";
            return;
        }
        if (dist <= _attackRange)
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (dist < Def.KeepDist * 0.6f)
            {
                Vector2 away = -_facing;
                MoveDirect(away * CurSpeed * 0.95f * dt);
                _facing = away;
            }
            else if (_cdTimer <= 0f)
            {
                StartAttack();
            }
            return;
        }
        MoveToward(player.Position, dt, 0.5f);
    }

    private void UpdateErratic(float dt, Player player)
    {
        float dist = Position.DistanceTo(player.Position);
        Vector2 to = player.Position - Position;
        Vector2 dir = to.LengthSquared() > 0.01f ? to.Normalized() : _facing;
        if (_state == "attack")
        {
            _facing = dir;
            if (!_hitDone && _stateTime >= 0.2f)
            {
                _hitDone = true;
                if (dist - 8f <= _attackRange + Radius + 16f) HitPlayer(player, 1f);
            }
            if (_stateTime >= 0.42f)
            {
                _state = "chase";
                _stateTime = 0f;
                _cdTimer = _attackCd;
            }
            return;
        }
        if (!Aggro || player.Dead)
        {
            _state = "idle";
            return;
        }
        if (dist - 8f <= _attackRange + Radius + 2f)
        {
            _facing = dir;
            if (_cdTimer <= 0f) StartAttack();
            return;
        }
        _wobble += dt * 5f;
        Vector2 perp = new(-dir.Y, dir.X);
        Vector2 move = (dir + perp * Mathf.Sin(_wobble) * 0.7f).Normalized();
        MoveDirect(move * CurSpeed * dt);
        _facing = move;
    }

    private void UpdateBoss(float dt, Player player)
    {
        float dist = Position.DistanceTo(player.Position);
        float frac = Hp / MaxHp;
        if (_bossPhase == 0 && frac < 0.66f)
        {
            _bossPhase = 1;
            SummonAdds(2);
            AudioManager.I?.PlaySfx("boss_roar", -2f);
            Level.Shake(4f, 0.4f);
            Game.I.Notify($"{DisplayName}召唤了亡灵！", new Color("#ff9a3c"));
        }
        else if (_bossPhase == 1 && frac < 0.33f)
        {
            _bossPhase = 2;
            _speed *= 1.3f;
            _attackCd *= 0.7f;
            SummonAdds(3);
            AudioManager.I?.PlaySfx("boss_roar", -1f);
            Level.Shake(5f, 0.5f);
            Game.I.Notify($"{DisplayName}狂暴了！", UiKit.Red);
        }

        if (_state == "attack")
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (!_hitDone && _stateTime >= 0.55f)
            {
                _hitDone = true;
                AudioManager.I?.PlaySfx("boss_slam", -1f);
                Level.Shake(5f, 0.3f);
                float slamR = Def.SlamRadius > 0f ? Def.SlamRadius : 76f;
                float slamMul = Def.SlamMul > 0f ? Def.SlamMul : 1.45f;
                Level.SpawnNovaFx(Combat.ParseType(Def.DmgType == "physical" ? "physical" : Def.DmgType), Position + new Vector2(0, -6), slamR);
                Level.SpawnParticles(Position + new Vector2(0, -6), 22, new Color("#c8a070"), 40f, 150f, 0.5f, 2.5f, 300f);
                if (Position.DistanceTo(player.Position) <= slamR)
                {
                    float amount = Weakened(Level.Rng.Range(_dmgMin, _dmgMax) * slamMul);
                    player.TakeDamage(amount, Combat.ParseType(Def.DmgType == "physical" ? "physical" : Def.DmgType), Mlvl);
                }
            }
            if (_stateTime >= 0.95f)
            {
                _state = "chase";
                _stateTime = 0f;
                _cdTimer = _attackCd;
            }
            return;
        }
        if (!Aggro || player.Dead)
        {
            _state = "idle";
            return;
        }
        // Optional boss projectile volley (used by the deeper Overlord variant)
        if (Def.VolleyInterval > 0f)
        {
            if (_bossVolleyTimer <= 0f) _bossVolleyTimer = Def.VolleyInterval;
            _bossVolleyTimer -= dt;
            if (_bossVolleyTimer <= 0f)
            {
                _bossVolleyTimer = Def.VolleyInterval;
                FireVolley(player);
            }
        }
        if (dist - 8f <= _attackRange + Radius + 10f)
        {
            Vector2 to = player.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (_cdTimer <= 0f) StartAttack();
            return;
        }
        MoveToward(player.Position, dt, 0.35f);
    }

    private void StartAttack()
    {
        _state = "attack";
        _stateTime = 0f;
        _hitDone = false;
        _anim = "attack";
        _animTime = 0f;
        if (!IsBoss) AudioManager.I?.PlaySfx("swing", -14f, 0.18f);
    }

    private void HitPlayer(Player player, float mul)
    {
        // 暗黑2 近战命中判定：怪物 AR vs 玩家防御
        float chance = Combat.HitChance(AttackRating, player.Defense, Mlvl, player.Data.Level);
        if (!Level.Rng.Chance(chance))
        {
            Level.FloatingText(player.Position + new Vector2(0, -32), "未命中", UiKit.Muted, 12);
            return;
        }
        if (player.TryAvoidMelee()) return;
        if (player.TryBlock()) return;
        float amount = Weakened(Level.Rng.Range(_dmgMin, _dmgMax) * mul);
        DamageType dtype = _eliteKind == 3 ? DamageType.Fire
            : _eliteKind == 6 ? DamageType.Magic
            : _eliteKind == 8 ? DamageType.Cold
            : _eliteKind == 9 ? DamageType.Lightning
            : Combat.ParseType(Def.DmgType);
        player.TakeDamage(amount, dtype, Mlvl);
        if (_eliteKind == 2) player.ApplyPoison(amount * 0.12f, 3.5f);
        if (_eliteKind == 8) player.ApplyChill(2.5f);
        if (_eliteKind == 9 && !player.Dead) player.TakeDamage(amount * 0.25f, DamageType.Lightning, Mlvl);
        if (_eliteKind == 7 && !Dead)
        {
            Hp = Mathf.Min(MaxHp, Hp + amount * 0.3f);
            _barTimer = 3f;
        }
    }

    private void FireProjectile(Player player)
    {
        Vector2 dir = (player.Position + new Vector2(0, -8) - (Position + new Vector2(0, -14)));
        if (dir.LengthSquared() < 0.01f) dir = _facing;
        dir = dir.Normalized();
        Vector2 start = Position + new Vector2(0, -14) + dir * (Radius + 5f);
        float amount = Weakened(Level.Rng.Range(_dmgMin, _dmgMax));
        DamageType ptype = _eliteKind == 3 ? DamageType.Fire
            : _eliteKind == 6 ? DamageType.Magic
            : _eliteKind == 8 ? DamageType.Cold
            : _eliteKind == 9 ? DamageType.Lightning
            : Combat.ParseType(Def.DmgType);
        bool bolt = ptype != DamageType.Physical;
        float speed = Def.ProjSpeed <= 0f ? 160f : Def.ProjSpeed;
        if (player != null && player.Stats != null)
            speed *= Mathf.Clamp(1f - player.Stats.ProjectileSlowPct / 100f, 0.25f, 1f);
        Level.SpawnProjectile(start, dir * speed, false, amount, ptype, false, 0f, bolt ? 5f : 4f,
            bolt ? Combat.ShotFx(ptype) : "fx/arrow.png", bolt ? 2 : 1, bolt ? 2 : 1, bolt ? 10f : 1f, 3.5f);
        AudioManager.I?.PlaySfx(bolt ? "enemy_cast" : "arrow", -10f, 0.12f);
    }

    private void SummonAdds(int count)
    {
        for (int i = 0; i < count; i++)
        {
            float a = Level.Rng.Range(0f, Mathf.Tau);
            Vector2 pos = Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 48f;
            if (Level.Map.IsBlockedAt(pos, 8f)) pos = Position + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 26f;
            string id = !string.IsNullOrEmpty(Def.AddId) ? Def.AddId : (i % 2 == 0 ? "skeleton" : "ghoul");
            if (!DataRegistry.Monsters.ContainsKey(id)) id = "skeleton";
            var e = Level.SpawnEnemy(id, pos, false, RegionDepth > 0 ? RegionDepth : Level.Depth);
            e.Aggro = true;
            Level.SpawnNovaFx(DamageType.Magic, pos + new Vector2(0, -6), 22f);
        }
    }

    /// <summary>Fires a fan of magic bolts at the player (deeper boss variant attack).</summary>
    private void FireVolley(Player player)
    {
        Vector2 dir = (player.Position + new Vector2(0, -8)) - (Position + new Vector2(0, -14));
        if (dir.LengthSquared() < 0.01f) dir = _facing;
        dir = dir.Normalized();
        float baseAngle = dir.Angle();
        int bolts = 5;
        float speed = Def.ProjSpeed > 0f ? Def.ProjSpeed : 150f;
        if (player != null && player.Stats != null)
            speed *= Mathf.Clamp(1f - player.Stats.ProjectileSlowPct / 100f, 0.25f, 1f);
        var dtype = Combat.ParseType(Def.DmgType);
        for (int i = 0; i < bolts; i++)
        {
            float a = baseAngle + (i - (bolts - 1) * 0.5f) * 0.22f;
            Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 start = Position + new Vector2(0, -14) + d * (Radius + 4f);
            float amount = Weakened(Level.Rng.Range(_dmgMin, _dmgMax) * 0.8f);
            Level.SpawnProjectile(start, d * speed, false, amount, dtype, false, 0f, 5f, Combat.ShotFx(dtype), 2, 2, 10f, 3.5f);
        }
        AudioManager.I?.PlaySfx("enemy_cast", -6f, 0.1f);
        Level.SpawnNovaFx(DamageType.Magic, Position + new Vector2(0, -8), 30f);
    }

    private void MoveToward(Vector2 target, float dt, float repathInterval)
    {
        _repathTimer -= dt;
        if (_path == null || _repathTimer <= 0f)
        {
            _repathTimer = repathInterval + Level.Rng.Range(0f, 0.2f);
            _path = Level.FindPath(Position, target, Radius * 0.85f);
            _pathIdx = 0;
        }
        if (_path == null || _pathIdx >= _path.Count) return;
        Vector2 wp = _path[_pathIdx];
        Vector2 to = wp - Position;
        float d = to.Length();
        float step = CurSpeed * dt;
        if (d <= step + 1f)
        {
            _pathIdx++;
            return;
        }
        Vector2 dir = to / d;
        MoveDirect(dir * step);
        _facing = dir;
    }

    private void MoveDirect(Vector2 delta)
    {
        float r = Radius * 0.8f;
        Vector2 np = Position + delta;
        if (!Level.Map.IsBlockedAt(np, r))
        {
            Position = np;
            _movedThisFrame = true;
            return;
        }
        Vector2 px = new(Position.X + delta.X, Position.Y);
        if (!Level.Map.IsBlockedAt(px, r))
        {
            Position = px;
            _movedThisFrame = true;
            return;
        }
        Vector2 py = new(Position.X, Position.Y + delta.Y);
        if (!Level.Map.IsBlockedAt(py, r))
        {
            Position = py;
            _movedThisFrame = true;
            return;
        }
        _path = null;
    }

    private void UpdateVisual(float dt)
    {
        int desiredRow;
        if (Mathf.Abs(_facing.X) >= Mathf.Abs(_facing.Y))
        {
            desiredRow = 2;
            _flip = _facing.X < 0f;
        }
        else
        {
            desiredRow = _facing.Y > 0f ? 0 : 1;
            _flip = false;
        }
        if (_meta.Rows == 1)
        {
            desiredRow = 0;
            _flip = _facing.X < 0f;
        }

        int[] frames;
        int fps;
        if (_state == "attack")
        {
            frames = _meta.Attack;
            fps = _meta.Rows == 1 ? 8 : 7;
        }
        else if (_movedThisFrame)
        {
            frames = _meta.Walk;
            fps = _meta.Rows == 1 ? 9 : 8;
        }
        else
        {
            frames = null;
            fps = 1;
        }

        int col;
        if (frames == null)
        {
            col = 0;
            _animTime = 0f;
            _anim = "idle";
        }
        else
        {
            if (_state == "attack" && _anim != "attack")
            {
                _anim = "attack";
                _animTime = 0f;
            }
            if (_state != "attack" && _anim == "attack")
            {
                _anim = "walk";
                _animTime = 0f;
            }
            if (_anim != "attack" && _anim != "walk") _anim = "walk";
            _animTime += dt;
            col = frames[(int)(_animTime * fps) % frames.Length];
        }
        if (desiredRow != _row || col != _frame)
        {
            _row = desiredRow;
            _frame = col;
            _sprite.RegionRect = new Rect2(col * _texCell, _row * _texCell, _texCell, _texCell);
        }
        _sprite.FlipH = _flip;

        // status tint
        Color tint = _baseTint;
        if (_chillTime > 0f) tint = new Color(tint.R * 0.72f, tint.G * 0.88f, tint.B * 1.2f);
        else if (_burnTime > 0f) tint = new Color(Mathf.Min(1.5f, tint.R * 1.15f), tint.G * 0.95f, tint.B * 0.9f);
        else if (_poisonTime > 0f) tint = new Color(tint.R * 0.85f, Mathf.Min(1.5f, tint.G * 1.15f), tint.B * 0.8f);
        if (_sprite.Modulate != tint) _sprite.Modulate = tint;

        bool vis = !IsBoss && (Hp < MaxHp - 0.5f || _barTimer > 0f || Aggro || Hovered || (Level.Player != null && Level.Player.AttackTarget == this));
        if (vis != _barVisible)
        {
            _barVisible = vis;
            _bar.QueueRedraw();
        }
        else if (_barVisible && _barTimer > 0f)
        {
            _bar.QueueRedraw();
        }
    }

    // ------------------------------------------------------------------ skills / status

    public void ApplyStun(float seconds)
    {
        if (seconds <= 0f || Dead || IsBoss) return; // bosses resist hard CC
        _stunTime = Mathf.Max(_stunTime, seconds);
        _state = "idle";
        _path = null;
        _barTimer = Mathf.Max(_barTimer, seconds);
    }

    public void ApplyFear(float seconds)
    {
        if (seconds <= 0f || Dead) return;
        _fearTime = Mathf.Max(_fearTime, IsBoss ? seconds * 0.5f : seconds);
        _state = "idle";
        _path = null;
    }

    public void ApplySlow(float seconds)
    {
        if (seconds <= 0f || Dead) return;
        _slowTime = Mathf.Max(_slowTime, seconds);
    }

    public void ApplyWeaken(float seconds, float pct)
    {
        if (seconds <= 0f || Dead) return;
        _weakenTime = Mathf.Max(_weakenTime, seconds);
        _weakenPct = Mathf.Max(_weakenPct, pct);
    }

    public void Knockback(float impulse, Vector2 dir)
    {
        if (impulse <= 0f || Dead || IsBoss || dir.LengthSquared() < 0.0001f) return;
        _knock += dir.Normalized() * impulse;
    }

    // ------------------------------------------------------------------ damage

    /// <summary>暗黑2 命中判定：玩家 AR vs 怪物防御。</summary>
    public bool RollHitFromPlayer(Player source)
    {
        if (source == null) return true;
        float chance = Combat.HitChance(source.Stats.AttackRating, Defense, source.Data.Level, Mlvl);
        return Level.Rng.Chance(chance);
    }

    // ---- status queries (UI / tests) ----
    public bool HasBurn => _burnTime > 0f && _burnDps > 0f;
    public bool HasPoison => _poisonTime > 0f && _poisonDps > 0f;
    public bool IsChilled => _chillTime > 0f;
    public bool IsStunned => _stunTime > 0f;
    public int EliteKind => _eliteKind;
    public bool IsGilded => _eliteKind == 11;
    public float StunTimeLeft => _stunTime;
    public float ChillTimeLeft => _chillTime;
    public float PoisonTimeLeft => _poisonTime;
    public float WeakenedTimeLeft => _weakenTime;
    public float SlowTimeLeft => _slowTime;
    public float SpeedForTest => CurSpeed;
    public float WeakenedForTest(float amount) => Weakened(amount);
    public void AdvanceStatusForTest(float dt) { UpdateStatus(dt); }
    public void StunTimeLeftResetForTest() { _stunTime = 0f; _chillTime = 0f; _burnTime = 0f; _burnDps = 0f; _poisonTime = 0f; _poisonDps = 0f; _weakenTime = 0f; _weakenPct = 0f; _slowTime = 0f; }

    public float TakeDamage(float amount, DamageType type, Player source, bool crit, bool isSkill, float penetration = 0f, float crushingChance = 0f)
    {
        if (Dead) return 0f;
        // elemental reaction / class-linkage state must be captured before this hit refreshes status timers
        bool wasPoisoned = _poisonTime > 0.3f && _poisonDps > 0f;
        bool wasChilled = _chillTime > 0.3f;
        bool wasBurning = _burnTime > 0.3f && _burnDps > 0f;
        bool wasAfflicted = wasPoisoned || wasChilled || wasBurning || _stunTime > 0.3f;
        float final = Combat.MitigateDamage(amount, type, _resist, penetration, playerTarget: false);
        if (final <= 0f)
        {
            // 免疫：打不动
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.62f), "免疫", UiKit.Muted, 12);
            Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -_cell * 0.4f), 1, 1, 1f, 0f, 0.2f,
                new Color(0.6f, 0.58f, 0.7f, 0.75f), loop: true, fadeOut: 0.25f, endScale: 0.5f);
            return 0f;
        }
        // 战士「战吼」被动：物理攻击命中处于元素异常/控制状态的目标时增伤（每级 +1.5%，上限 +45%）
        if (type == DamageType.Physical && wasAfflicted && source?.Data != null)
        {
            int warCry = source.Data.SkillLevel("w_war_cry");
            if (warCry > 0) final *= 1f + Mathf.Min(0.45f, warCry * 0.015f);
        }
        Hp -= final;
        _flash = 1f;
        _barTimer = 3f;
        Aggro = true;
        if (source != null) _lastAttacker = source;

        // 压碎打击（暗黑2 Crushing Blow）：按目标当前生命百分比削减
        if (type == DamageType.Physical && crushingChance > 0f && Level.Rng.Chance(Mathf.Clamp(crushingChance, 0f, 100f) / 100f))
        {
            float frac = IsBoss || Elite ? 0.125f : 0.25f;
            float physRes = Mathf.Clamp(_resist[(int)DamageType.Physical], -100f, 75f);
            float extra = Mathf.Max(1f, Mathf.Round(Hp * frac * (1f - physRes / 100f)));
            Hp -= extra;
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.45f), $"压碎 -{extra:0}", new Color("#ffb040"), 12);
        }

        // status effects
        if (type == DamageType.Fire)
        {
            _burnTime = Mathf.Max(_burnTime, 3f);
            _burnDps = Mathf.Max(_burnDps, final * 0.12f);
        }
        else if (type == DamageType.Poison)
        {
            // 猎影者「剧毒标枪」被动：延长中毒时长（每级 +0.25s）并提高毒伤系数（每级 +0.5%）
            int plague = source?.Data != null ? source.Data.SkillLevel("h_plague_javelin") : 0;
            float dur = 4f + Mathf.Min(3f, plague * 0.25f);
            float dpsMul = 0.10f + Mathf.Min(0.08f, plague * 0.005f);
            _poisonTime = Mathf.Max(_poisonTime, dur);
            _poisonDps = Mathf.Max(_poisonDps, final * dpsMul);
        }
        else if (type == DamageType.Cold)
        {
            // 猎影者「冰霜箭」被动：延长冰冷持续（每级 +0.1s）
            int iceArrow = source?.Data != null ? source.Data.SkillLevel("h_ice_arrow") : 0;
            _chillTime = Mathf.Max(_chillTime, 2f + Mathf.Min(2f, iceArrow * 0.1f));
        }

        if (source != null && !IsBoss && _eliteKind != 10)
        {
            Vector2 dir = Position - source.Position;
            if (dir.LengthSquared() > 0.01f) _knock += dir.Normalized() * (Elite ? 90f : 150f);
        }

        // ---- elemental reactions ----
        // 燃爆：火焰命中中毒目标 → 立即引爆毒素并波及周围敌人
        if (type == DamageType.Fire && wasPoisoned)
        {
            float fireBonus = source?.Stats != null ? Mathf.Clamp(source.Stats.FireDmgPct, 0f, 300f) : 0f;
            float burst = Mathf.Max(4f, _poisonDps * 3.2f + final * 0.25f) * (1f + fireBonus / 200f);
            _poisonTime = 0f;
            _poisonDps = 0f;
            Hp -= burst;
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), $"燃爆 -{burst:0}", new Color("#ffb040"), 12);
            Level.SpawnNovaFx(DamageType.Fire, Position + new Vector2(0, -_cell * 0.35f), 46f);
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 12, new Color("#ffb040"), 40f, 140f, 0.4f, 2f, 40f);
            Level.Shake(2.4f, 0.14f);
            Achievements.OnEvent("reaction");
            foreach (var e in Level.EnemiesInRadius(Position, 46f))
            {
                if (e == null || !IsInstanceValid(e) || e == this || e.Dead) continue;
                e.TakeReactionDamage(burst * 0.45f, DamageType.Fire, source);
            }
        }
        // 蒸爆：火焰命中冰冷目标 → 蒸发并造成额外爆发
        else if (type == DamageType.Fire && wasChilled)
        {
            _chillTime = 0f;
            float fireBonus2 = source?.Stats != null ? Mathf.Clamp(source.Stats.FireDmgPct, 0f, 300f) : 0f;
            float burst = Mathf.Max(4f, final * 0.35f) * (1f + fireBonus2 / 200f);
            Hp -= burst;
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), $"蒸爆 -{burst:0}", new Color("#ffd0a0"), 12);
            Level.SpawnNovaFx(DamageType.Fire, Position + new Vector2(0, -_cell * 0.35f), 38f);
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 10, new Color("#ffe6cc"), 30f, 110f, 0.45f, 2f, -80f);
            Achievements.OnEvent("reaction");
        }
        // 冻结：冰霜连续命中冰冷目标 → 冻结（Boss 改为碎冰爆发）
        else if (type == DamageType.Cold && wasChilled)
        {
            _chillTime = 0f;
            float coldBonus = source?.Stats != null ? Mathf.Clamp(source.Stats.ColdDmgPct, 0f, 300f) : 0f;
            int coldMastery = source?.Data != null ? source.Data.SkillLevel("m_cold_mastery") : 0;
            int freezePassive = source?.Data != null ? source.Data.SkillLevel("h_freezing_arrow") : 0;
            // Use this enemy's own region modifier, not the player's active region's.
            int freezeRegion = RegionDepth > 0 ? RegionDepth : (source?.Level?.Depth ?? Mlvl);
            float floorFreeze = Level?.ModifierForRegion(freezeRegion)?.FreezeBonus ?? 0f;
            Achievements.OnEvent("reaction");
            if (!IsBoss)
            {
                float freeze = Mathf.Min(4f, 1.4f + coldMastery * 0.12f + freezePassive * 0.06f + floorFreeze + coldBonus / 600f);
                ApplyStun(freeze);
                Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), $"冻结! ({freeze:0.0}s)", new Color("#8ad8ff"), 12);
                Level.SpawnNovaFx(DamageType.Cold, Position + new Vector2(0, -_cell * 0.35f), 40f);
                Level.SpawnFx("fx/ice_shard.png", Position + new Vector2(0, -_cell * 0.35f), 2, 2, 10f, 0f, 1.1f, new Color("#bfe8ff"));
            }
            else
            {
                float burst = Mathf.Max(4f, final * 0.35f) * (1f + coldBonus / 200f);
                Hp -= burst;
                Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), $"碎冰 -{burst:0}", new Color("#8ad8ff"), 12);
            }
        }
        // 导电：雷电命中冰冷目标 → 向周围敌人弹跳连锁闪电
        else if (type == DamageType.Lightning && wasChilled)
        {
            _chillTime = 0f;
            float chain = Mathf.Max(4f, final * 0.45f);
            int hits = 0;
            foreach (var e2 in Level.EnemiesInRadius(Position, 90f))
            {
                if (hits >= 3) break;
                if (e2 == null || !IsInstanceValid(e2) || e2 == this || e2.Dead) continue;
                e2.TakeReactionDamage(chain, DamageType.Lightning, source);
                hits++;
            }
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), "导电!", new Color("#ffe066"), 12);
            Level.SpawnNovaFx(DamageType.Lightning, Position + new Vector2(0, -_cell * 0.35f), 56f);
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 10, new Color("#ffe066"), 50f, 160f, 0.35f, 2f, 20f);
            Achievements.OnEvent("reaction");
        }
        // 腐蚀：毒素命中燃烧目标 → 熄灭并削弱护甲/造成易伤
        else if (type == DamageType.Poison && wasBurning)
        {
            _burnTime = 0f;
            _burnDps = 0f;
            float burst = Mathf.Max(3f, final * 0.2f);
            Hp -= burst;
            ApplyWeaken(5f, 20f);
            Level.FloatingText(Position + new Vector2(0, -_cell * 0.78f), $"腐蚀 -{burst:0}", new Color("#9ae05a"), 12);
            Level.SpawnNovaFx(DamageType.Poison, Position + new Vector2(0, -_cell * 0.35f), 34f);
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.35f), 8, new Color("#9ae05a"), 20f, 80f, 0.5f, 2f, 60f);
            Achievements.OnEvent("reaction");
        }

        Color col = crit ? new Color("#ffe066") : Combat.TypeColor(type);
        string txt = Mathf.RoundToInt(final).ToString();
        if (crit) txt += "!";
        Level.FloatingText(Position + new Vector2(0, -_cell * 0.62f), txt, col, 12, crit);
        if (crit)
        {
            Level.SpawnFx("fx/hit.png", Position + new Vector2(0, -_cell * 0.4f), 4, 4, 22f, 0f, 0.55f, new Color("#ffe066"));
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.4f), 8, new Color("#ffe066"), 40f, 130f, 0.32f, 2f, 60f);
            Level.Shake(2.2f, 0.12f);
        }

        Color bloodCol = Def.Id == "skeleton" || Def.Id == "archer" ? new Color("#e8e0c8")
            : Def.Id == "golem" ? new Color("#9a9aac")
            : new Color("#b02a2a");
        Level.Blood(Position + new Vector2(0, -_cell * 0.4f), bloodCol, crit ? 8 : 5);
        if (type == DamageType.Fire)
            Level.SpawnParticles(Position + new Vector2(0, -_cell * 0.4f), 4, new Color("#ff9a3c"), 20f, 70f, 0.4f, 2f, -60f);
        Level.PlaySfxThrottled(string.IsNullOrEmpty(Def.SfxHit) ? "hit_flesh" : Def.SfxHit, -10f, 0.05f);

        if (Hp <= 0f)
        {
            Hp = 0f;
            Die(source);
        }
        return final;
    }

    /// <summary>Secondary damage from an elemental reaction (splash / burst): no status change and no recursive reactions.</summary>
    public void TakeReactionDamage(float amount, DamageType type, Player source)
    {
        if (Dead) return;
        float final = Combat.MitigateDamage(amount, type, _resist, 0f, playerTarget: false);
        if (final <= 0f) return;
        Hp -= final;
        _flash = 1f;
        _barTimer = 3f;
        Aggro = true;
        if (source != null) _lastAttacker = source;
        Level.FloatingText(Position + new Vector2(0, -_cell * 0.5f), Mathf.RoundToInt(final).ToString(), Combat.TypeColor(type), 10);
        if (Hp <= 0f)
        {
            Hp = 0f;
            Die(source);
        }
    }

    private void Die(Player source)
    {
        if (Dead) return;
        Dead = true;
        _deadTimer = 0f;
        _barVisible = false;
        _bar.QueueRedraw();
        source?.GainXp((int)XpValue);
        AudioManager.I?.PlaySfx(IsBoss ? "boss_roar" : "enemy_die", IsBoss ? 0f : -9f, 0.1f);
        Color bloodCol = Def.Id == "skeleton" || Def.Id == "archer" ? new Color("#e8e0c8")
            : Def.Id == "golem" ? new Color("#9a9aac")
            : new Color("#b02a2a");
        Level.Blood(Position + new Vector2(0, -_cell * 0.4f), bloodCol, IsBoss ? 40 : 14);
        if (IsBoss) Level.Shake(6f, 0.6f);
        Level.OnEnemyKilled(this);
    }
}
