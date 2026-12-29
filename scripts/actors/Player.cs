using System;
using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>The player-controlled wanderer: movement, attacks, skills, stats and progression.</summary>
public partial class Player : Node2D
{
    public Level Level;
    public SaveData Data => Game.I.Data;
    public PlayerStats Stats;
    public float Hp, Mp, MaxHp, MaxMp;
    public bool Dead;
    public Vector2 Facing = Vector2.Down;
    public Enemy AttackTarget;
    public Action Interact;

    private Vector2 _interactPos;
    private Sprite2D _sprite, _shadow;
    private ShaderMaterial _flashMat;
    private float _flash;
    private PointLight2D _light;
    private ActorMeta _meta;
    private int _cell;
    private Texture2D _sheet;

    private string _anim = "idle";
    private float _animTime;
    private int _animFrame = -1, _lastRow = -1;
    private bool _animLocked;
    private int _dirRow;
    private bool _flipH;
    private bool _movedThisFrame;

    private List<Vector2> _path;
    private int _pathIdx;
    private bool _hasMoveTarget;
    private float _repathTimer;
    private float _attackCd;
    private float _attackTimer = -1f;
    private bool _attackHitDone;
    private int _pendingSkill = -1;
    private Vector2 _pendingAim;
    private float[] _skillCd = System.Array.Empty<float>();
    private float _whirlTimer, _whirlTickTimer;
    private AnimFx _whirlFx;
    private SkillDef _whirlDef;
    private int _whirlLvl;
    private float _dashTimer, _dashSpeed;
    private Vector2 _dashDir;
    private SkillDef _dashDef;
    private int _dashLvl;
    private float _invulnTimer;
    private readonly HashSet<Enemy> _dashHit = new();
    private float _potionCd;
    private float _time;
    private float _deathTimer;
    private bool _deathReported;
    private float _burnTime, _burnDps, _burnTick;
    private float _poisonTime, _poisonDps, _poisonTick;
    private float _chillTime;
    private int _frenzyStacks;
    private float _frenzyTime;
    private float _guardTime, _guardPct;
    private float _berserkTime;
    private bool _procLock;
    private float _interactRepathCd;
    private int _interactPathFails;
    /// <summary>Diagnostic: number of interaction path attempts since the last target (bounded).</summary>
    public int InteractRepathCount;

    public float MoveSpeed => 98f * Stats.MoveSpeed / 100f * (_chillTime > 0f ? 0.8f : 1f) * (1f + _frenzyStacks * 5f / 100f);
    public bool IsMoving => _movedThisFrame;

    public override void _Ready()
    {
        DataRegistry.EnsureLoaded();
        // Cooldown slots are sized from the skill table so adding skills to data/skills.json
        // does not silently break casting beyond index 3.
        _skillCd = new float[Math.Max(1, DataRegistry.Skills.Count)];
        _meta = DataRegistry.Actors["hero"];
        _cell = HeroSprite.TexCell;
        _sheet = HeroSprite.Get(Data);

        _shadow = new Sprite2D { Texture = UiKit.Tex("fx/shadow.png") };
        AddChild(_shadow);

        _sprite = new Sprite2D
        {
            Texture = _sheet,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, _cell, _cell),
            // 2x upscaled sheet drawn at half logical scale (offset kept at -(logicalCell/2 - 2) = -14)
            Offset = new Vector2(0, -(HeroSprite.Cell / 2f - 2f) * 2f),
            Scale = Vector2.One * 0.5f,
        };
        _flashMat = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/flash.gdshader") };
        _sprite.Material = _flashMat;
        AddChild(_sprite);

        _light = new PointLight2D
        {
            Texture = UiKit.Tex("fx/light.png"),
            TextureScale = 1.4f,
            Color = new Color(1f, 0.88f, 0.7f),
            Energy = 0.95f,
        };
        AddChild(_light);

        RecalcStats(full: true);
    }

    /// <summary>Applies the current floor's environment modifier on top of computed stats.</summary>
    private void ApplyFloorModifier(PlayerStats s)
    {
        var mod = Level?.Modifier;
        if (mod == null || s == null) return;
        s.FireDmgPct += mod.FireDmgPct;
        s.ColdDmgPct += mod.ColdDmgPct;
        s.LightningDmgPct += mod.LightningDmgPct;
        s.PoisonDmgPct += mod.PoisonDmgPct;
        if (mod.ResAll != 0f)
        {
            s.ResFire = Mathf.Clamp(s.ResFire + mod.ResAll, -100f, 75f);
            s.ResCold = Mathf.Clamp(s.ResCold + mod.ResAll, -100f, 75f);
            s.ResLightning = Mathf.Clamp(s.ResLightning + mod.ResAll, -100f, 75f);
            s.ResPoison = Mathf.Clamp(s.ResPoison + mod.ResAll, -100f, 75f);
            s.ResMagic = Mathf.Clamp(s.ResMagic + mod.ResAll, -100f, 75f);
        }
        if (mod.DodgeChance != 0f) s.DodgeChance = Mathf.Clamp(s.DodgeChance + mod.DodgeChance, 0f, 40f);
        if (mod.ManaCostPct != 0f) s.ManaCostPct = Mathf.Clamp(s.ManaCostPct + mod.ManaCostPct, -75f, 50f);
        if (mod.MoveSpeedPct != 0f) s.MoveSpeed *= 1f + mod.MoveSpeedPct / 100f;
        if (mod.MagicFind != 0f) s.MagicFind += mod.MagicFind;
        if (mod.GoldFind != 0f) s.GoldFind = Mathf.Clamp(s.GoldFind + mod.GoldFind, 0f, 400f);
        if (mod.CritChance != 0f) s.CritChance += mod.CritChance;
    }

    public void ApplyChill(float seconds) { _chillTime = Mathf.Max(_chillTime, seconds); }

    public void RecalcStats(bool full)
    {
        float oldMaxHp = MaxHp, oldMaxMp = MaxMp;
        Stats = Data.ComputeStats();
        ApplyFloorModifier(Stats);
        RefreshSkin();
        MaxHp = Stats.MaxHp;
        MaxMp = Stats.MaxMp;
        if (full)
        {
            Hp = MaxHp;
            Mp = MaxMp;
        }
        else
        {
            if (MaxHp > oldMaxHp) Hp += MaxHp - oldMaxHp;
            if (MaxMp > oldMaxMp) Mp += MaxMp - oldMaxMp;
            Hp = Mathf.Clamp(Hp, 0f, MaxHp);
            Mp = Mathf.Clamp(Mp, 0f, MaxMp);
        }
    }

    /// <summary>Rebuilds the hero sprite sheet from the currently equipped gear (visual equipment effects).</summary>
    private void RefreshSkin()
    {
        if (_sprite == null) return;
        var tex = HeroSprite.Get(Data);
        if (_sprite.Texture != tex) _sprite.Texture = tex;
        _sheet = tex;
    }

    public float SkillCooldown(int index) => index >= 0 && index < _skillCd.Length ? _skillCd[index] : 0f;
    /// <summary>Seconds between basic attacks (weapon attack speed + attackSpeed bonus).</summary>
    public float AttackInterval => Mathf.Max(0.15f, 1f / Mathf.Max(0.2f, Stats.WeaponAps * (1f + (Stats.AttackSpeed + _frenzyStacks * 8f) / 100f)));
    public int FrenzyStacks => _frenzyStacks;
    public float AttackCooldownFrac => Mathf.Clamp(_attackCd, 0f, 1f);
    public float PotionCooldown => _potionCd;
    public bool IsWhirling => _whirlTimer > 0;

    // ------------------------------------------------------------------ update

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _time += dt;
        if (Dead)
        {
            _deathTimer += dt;
            Modulate = new Color(0.5f, 0.32f, 0.34f, 1f);
            if (!_deathReported && _deathTimer > 0.85f)
            {
                _deathReported = true;
                Game.I.OnPlayerDied();
            }
            return;
        }

        _attackCd = Mathf.Max(0f, _attackCd - dt);
        for (int i = 0; i < _skillCd.Length; i++) _skillCd[i] = Mathf.Max(0f, _skillCd[i] - dt);
        _potionCd = Mathf.Max(0f, _potionCd - dt);
        TryAutoPotion();
        _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);
        if (_frenzyTime > 0f)
        {
            _frenzyTime -= dt;
            if (_frenzyTime <= 0f) _frenzyStacks = 0;
        }
        if (_guardTime > 0f) _guardTime = Mathf.Max(0f, _guardTime - dt);
        if (_berserkTime > 0f) _berserkTime = Mathf.Max(0f, _berserkTime - dt);
        if (_flash > 0f)
        {
            _flash = Mathf.Max(0f, _flash - dt * 5.5f);
            _flashMat.SetShaderParameter("flash", _flash);
        }
        if (UpdateStatus(dt)) return;
        Hp = Mathf.Min(MaxHp, Hp + Stats.HpRegen * dt);
        Mp = Mathf.Min(MaxMp, Mp + Stats.MpRegen * dt);
        _light.Energy = 0.95f + 0.05f * Mathf.Sin(_time * 4.2f) + 0.03f * Mathf.Sin(_time * 9.1f);

        Color tint = Colors.White;
        if (_chillTime > 0f) tint = new Color(0.75f, 0.9f, 1.2f);
        else if (_burnTime > 0f) tint = new Color(1.2f, 0.92f, 0.85f);
        else if (_poisonTime > 0f) tint = new Color(0.85f, 1.18f, 0.8f);
        if (_sprite.Modulate != tint) _sprite.Modulate = tint;

        // ---- froststep dash ----
        if (_dashTimer > 0f)
        {
            _movedThisFrame = false;
            UpdateDash(dt);
            UpdateAnimation(dt);
            return;
        }

        bool modal = Game.I.Ui != null && Game.I.Ui.IsModalOpen;
        _movedThisFrame = false;

        // ---- movement input ----
        Vector2 wasd = Vector2.Zero;
        if (!modal)
        {
            if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) wasd.X -= 1f;
            if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) wasd.X += 1f;
            if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) wasd.Y -= 1f;
            if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) wasd.Y += 1f;
        }
        bool busy = _attackTimer >= 0f;

        if (wasd != Vector2.Zero && !busy)
        {
            wasd = wasd.Normalized();
            StopPath();
            AttackTarget = null;
            Interact = null;
            _pendingSkill = -1;
            float speed = MoveSpeed * (_whirlTimer > 0f ? 0.85f : 1f);
            TryMove(wasd * speed * dt);
            Facing = wasd;
            _movedThisFrame = true;
        }
        else if (_hasMoveTarget && !busy)
        {
            FollowPath(dt);
        }

        // ---- interaction ----
        if (Interact != null)
        {
            if (Position.DistanceTo(_interactPos) <= 36f)
            {
                var act = Interact;
                Interact = null;
                _interactPathFails = 0;
                InteractRepathCount = 0;
                StopPath();
                act?.Invoke();
            }
            else if (!_hasMoveTarget && !busy)
            {
                // Throttle repathing: a target behind a sealed gate / void has no A* route, and
                // retrying MoveTo every frame used to run a full-world A* search at 60 Hz forever.
                _interactRepathCd -= dt;
                if (_interactRepathCd <= 0f)
                {
                    _interactRepathCd = 0.35f;
                    InteractRepathCount++;
                    MoveTo(_interactPos, clearInteract: false);
                    if (_hasMoveTarget) _interactPathFails = 0;
                    else if (++_interactPathFails >= 2)
                    {
                        Interact = null;
                        _interactPathFails = 0;
                        Game.I?.Notify("无法抵达目标", UiKit.Muted);
                        AudioManager.I?.PlaySfx("error", -12f);
                    }
                }
            }
        }

        // ---- attack target ----
        if (AttackTarget != null)
        {
            if (!IsInstanceValid(AttackTarget) || AttackTarget.Dead)
            {
                AttackTarget = null;
            }
            else
            {
                Vector2 to = AttackTarget.Position - Position;
                float dist = to.Length() - AttackTarget.Radius;
                Vector2 dir = to.LengthSquared() > 0.001f ? to.Normalized() : Facing;
                float range = 36f;
                if (dist > range)
                {
                    if (!busy)
                    {
                        Facing = dir;
                        _repathTimer -= dt;
                        if (_repathTimer <= 0f || _path == null)
                        {
                            _repathTimer = 0.22f;
                            _path = Level.FindPath(Position, AttackTarget.Position, 7f);
                            _pathIdx = 0;
                            _hasMoveTarget = _path.Count > 0;
                        }
                    }
                }
                else
                {
                    StopPath();
                    Facing = dir;
                    if (!busy && _attackCd <= 0f) StartBasicAttack(dir);
                }
            }
        }

        // ---- attack / cast resolution ----
        if (_attackTimer >= 0f)
        {
            _attackTimer += dt;
            if (!_attackHitDone && _attackTimer >= 0.1f)
            {
                _attackHitDone = true;
                if (_pendingSkill >= 0)
                {
                    var def = DataRegistry.Skills[_pendingSkill];
                    int lvl = Data.SkillLevel(def.Id);
                    if (lvl > 0) ExecuteSkill(_pendingSkill, def, lvl, _pendingAim);
                    _pendingSkill = -1;
                }
                else
                {
                    ApplyBasicHit();
                }
            }
            if (_attackTimer >= 0.32f)
            {
                _attackTimer = -1f;
                _animLocked = false;
            }
        }

        // ---- whirlwind ----
        if (_whirlTimer > 0f)
        {
            _whirlTimer -= dt;
            _whirlTickTimer -= dt;
            if (_whirlFx != null && IsInstanceValid(_whirlFx))
            {
                _whirlFx.Rotation += dt * 13f;
                _whirlFx.Position = Position + new Vector2(0, -10);
            }
            if (_whirlTickTimer <= 0f && _whirlDef != null)
            {
                _whirlTickTimer = Mathf.Max(0.1f, _whirlDef.Tick);
                var whirlType = Combat.ParseType(_whirlDef.DamageType);
                var dmg = CalcSkillDamage(_whirlDef, _whirlLvl, whirlType);
                foreach (var e in Level.EnemiesInRadius(Position, _whirlDef.Radius > 0f ? _whirlDef.Radius : 58f))
                    ApplyPlayerDamage(e, dmg, isSkill: true);
            }
            if (_whirlTimer <= 0f)
            {
                if (_whirlFx != null && IsInstanceValid(_whirlFx)) _whirlFx.QueueFree();
                _whirlFx = null;
            }
        }

        UpdateAnimation(dt);
    }

    // ------------------------------------------------------------------ animation

    private void UpdateAnimation(float dt)
    {
        if (Mathf.Abs(Facing.X) >= Mathf.Abs(Facing.Y))
        {
            _dirRow = 2;
            _flipH = Facing.X < 0f;
        }
        else
        {
            _dirRow = Facing.Y > 0f ? 0 : 1;
            _flipH = false;
        }
        string want;
        int fps;
        if (_animLocked)
        {
            want = "attack";
            fps = 11;
        }
        else if (_movedThisFrame)
        {
            want = "walk";
            fps = 9;
        }
        else
        {
            want = "idle";
            fps = 1;
        }
        if (want != _anim)
        {
            _anim = want;
            _animTime = 0f;
            _animFrame = -1;
        }
        int col;
        if (_anim == "idle")
        {
            col = 0;
        }
        else
        {
            _animTime += dt;
            int[] frames = _anim == "walk" ? _meta.Walk : _meta.Attack;
            col = frames[(int)(_animTime * fps) % frames.Length];
        }
        if (col != _animFrame || _dirRow != _lastRow)
        {
            _animFrame = col;
            _lastRow = _dirRow;
            _sprite.RegionRect = new Rect2(col * _cell, _dirRow * _cell, _cell, _cell);
        }
        _sprite.FlipH = _flipH;
    }

    // ------------------------------------------------------------------ movement

    public void MoveTo(Vector2 target, bool clearInteract = true)
    {
        if (Dead) return;
        AttackTarget = null;
        if (clearInteract) Interact = null;
        _hasMoveTarget = true;
        _path = Level.FindPath(Position, target, 7f);
        _pathIdx = 0;
        if (_path == null || _path.Count == 0)
        {
            _hasMoveTarget = false;
            _path = null;
        }
    }

    public void StopPath()
    {
        _hasMoveTarget = false;
        _path = null;
        _interactRepathCd = 0.35f;
    }

    public void SetAttackTarget(Enemy e)
    {
        if (Dead) return;
        AttackTarget = e;
        Interact = null;
        StopPath();
        _repathTimer = 0f;
    }

    public void WalkToInteract(Vector2 pos, Action act)
    {
        if (Dead) return;
        AttackTarget = null;
        if (Position.DistanceTo(pos) <= 36f)
        {
            Interact = null;
            act?.Invoke();
            return;
        }
        Interact = act;
        _interactPos = pos;
        _interactRepathCd = 0f;
        _interactPathFails = 0;
        InteractRepathCount = 0;
        MoveTo(pos, clearInteract: false);
    }

    private void FollowPath(float dt)
    {
        if (_path == null || _pathIdx >= _path.Count)
        {
            _hasMoveTarget = false;
            _path = null;
            return;
        }
        Vector2 wp = _path[_pathIdx];
        Vector2 to = wp - Position;
        float d = to.Length();
        float step = MoveSpeed * (_whirlTimer > 0f ? 0.85f : 1f) * dt;
        if (d <= step + 0.5f)
        {
            Position = wp;
            _pathIdx++;
            if (_pathIdx >= _path.Count)
            {
                _hasMoveTarget = false;
                _path = null;
            }
        }
        else
        {
            Vector2 dir = to / d;
            Facing = dir;
            if (!TryMove(dir * step))
            {
                StopPath();
                return;
            }
        }
        _movedThisFrame = true;
    }

    private bool TryMove(Vector2 delta)
    {
        Vector2 np = Position + delta;
        if (!Level.Map.IsBlockedAt(np, 7f))
        {
            Position = np;
            return true;
        }
        Vector2 px = new(Position.X + delta.X, Position.Y);
        if (!Level.Map.IsBlockedAt(px, 7f))
        {
            Position = px;
            return true;
        }
        Vector2 py = new(Position.X, Position.Y + delta.Y);
        if (!Level.Map.IsBlockedAt(py, 7f))
        {
            Position = py;
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------ attacks & skills

    private void StartBasicAttack(Vector2 dir)
    {
        _attackCd = AttackInterval;
        _animLocked = true;
        _anim = "attack";
        _animTime = 0f;
        _animFrame = -1;
        _attackTimer = 0f;
        _attackHitDone = false;
        _pendingSkill = -1;
        _pendingAim = dir;
        AudioManager.I?.PlaySfx("swing", -9f, 0.14f);
    }

    private void ApplyBasicHit()
    {
        Vector2 dir = _pendingAim.LengthSquared() > 0.01f ? _pendingAim.Normalized() : Facing;
        var dmg = CalcBasic();
        var targets = new List<Enemy>();
        if (AttackTarget != null && IsInstanceValid(AttackTarget) && !AttackTarget.Dead)
        {
            Vector2 to = AttackTarget.Position - Position;
            if (to.Length() - AttackTarget.Radius <= 50f) targets.Add(AttackTarget);
        }
        if (targets.Count == 0)
        {
            foreach (var e in Level.EnemiesInArc(Position, dir, 44f, 100f)) targets.Add(e);
        }
        foreach (var e in targets) ApplyPlayerDamage(e, dmg, isSkill: false);
        Level.SpawnFx("fx/slash.png", Position + dir * 16f + new Vector2(0, -10), 4, 4, 20f, dir.Angle(), 0.45f);
    }

    private float RollWeapon() => Level.Rng.Range(Stats.WeaponMin, Stats.WeaponMax);

    /// <summary>防御值（暗黑2 Defense）：供敌人命中判定使用。</summary>
    public float Defense
    {
        get
        {
            if (Stats == null) return 0f;
            if (_berserkTime > 0f) return 0f;
            return Stats.Armor * (1f + (_guardTime > 0f ? _guardPct / 100f : 0f));
        }
    }

    /// <summary>
    /// 暗黑2 武器类型主属性加成：
    /// 剑/斧/锤/巨剑 → 力量；匕首 → 敏捷；法杖 → 精力。
    /// </summary>
    public float WeaponStatMultiplier()
    {
        return Stats.WeaponType switch
        {
            "dagger" => 1f + Stats.Dexterity * 0.012f,
            "wand" => 1f + Stats.Energy * 0.01f,
            "bow" or "crossbow" or "javelin" or "spear" => 1f + Stats.Dexterity * 0.012f,
            "polearm" => 1f + Stats.Strength * 0.012f,
            _ => 1f + Stats.Strength * 0.01f,
        };
    }

    private bool RollCrit()
    {
        // 暗黑2：致命打击（Deadly Strike）与暴击几率相加，上限 75%
        float chance = Combat.CritChancePercent(Stats.CritChance, Stats.DeadlyStrike);
        return Level.Rng.Chance(chance / 100f);
    }

    private void ApplyCritAndMore(ref float dmg)
    {
        // 增伤独立乘区（More）
        dmg *= 1f + Stats.DamageMore / 100f;
    }

    public float ElementPct(DamageType type) => type switch
    {
        DamageType.Fire => Stats.FireDmgPct,
        DamageType.Cold => Stats.ColdDmgPct,
        DamageType.Lightning => Stats.LightningDmgPct,
        DamageType.Poison => Stats.PoisonDmgPct,
        _ => 0f,
    };

    private float SynergyMult(SkillDef def) => 1f + DataRegistry.SynergyPercent(def, Data) / 100f;

    /// <summary>Unified skill damage calculation (weapon-scaled or spell-scaled) with D2 multipliers & synergy.</summary>
    public DamageInfo CalcSkillDamage(SkillDef def, int lvl, DamageType type, float coeffOverride = -1f, bool rollCrit = true)
    {
        bool weaponScale = def.Scale == "weapon";
        float elem = 1f + ElementPct(type) / 100f;
        float synergy = SynergyMult(def);
        float dmg;
        if (weaponScale)
        {
            float coeff = coeffOverride >= 0f ? coeffOverride : (def.WeaponCoeff > 0f ? def.WeaponCoeff : 1f);
            dmg = (def.Base + def.PerLevel * (lvl - 1)) + RollWeapon() * coeff;
            dmg *= WeaponStatMultiplier() * (1f + Stats.DamagePct / 100f) * elem * synergy;
        }
        else
        {
            dmg = (def.Base + def.PerLevel * (lvl - 1) + Stats.SpellPower)
                  * (1f + Stats.Energy * 0.012f) * (1f + Stats.DamagePct / 100f) * elem * synergy;
        }
        dmg *= 1f + Stats.DamageMore / 100f;
        bool crit = rollCrit && RollCrit();
        if (crit) dmg *= Combat.CritMultiplier(Stats.CritDamage);
        return new DamageInfo
        {
            Amount = dmg,
            Type = type,
            IsCrit = crit,
            IsSkill = true,
            UsesAr = def.UsesAr,
            Penetration = Stats.Penetration,
            CrushingChance = weaponScale ? Stats.CrushingBlow : 0f,
        };
    }

    public DamageInfo CalcBasic()
    {
        float dmg = RollWeapon() * WeaponStatMultiplier() * (1f + Stats.DamagePct / 100f);
        ApplyCritAndMore(ref dmg);
        bool crit = RollCrit();
        if (crit) dmg *= Combat.CritMultiplier(Stats.CritDamage);
        return new DamageInfo
        {
            Amount = dmg,
            Type = DamageType.Physical,
            IsCrit = crit,
            UsesAr = true,
            Penetration = Stats.Penetration,
            CrushingChance = Stats.CrushingBlow,
        };
    }

    public DamageInfo CalcPhysicalSkill(SkillDef def, int lvl, float weaponCoeff)
        => CalcSkillDamage(def, lvl, Combat.ParseType(def.DamageType), weaponCoeff);

    public DamageInfo CalcSpellSkill(SkillDef def, int lvl, DamageType type = DamageType.Fire)
        => CalcSkillDamage(def, lvl, type);

    public void TryCastSkill(int index, Vector2 aimWorld)
    {
        if (Dead || index < 0 || index >= DataRegistry.Skills.Count) return;
        var def = DataRegistry.Skills[index];
        if (def.ClassId != Data.ClassId) return;
        if (!DataRegistry.IsCastable(def)) return;
        int lvl = Data.SkillLevel(def.Id);
        if (lvl <= 0)
        {
            Game.I.Notify($"{def.Name} 尚未学习（需要等级 {def.ReqLevel} 与前置技能）", UiKit.Muted);
            AudioManager.I?.PlaySfx("error", -8f);
            return;
        }
        if (index >= _skillCd.Length) return;
        if (_skillCd[index] > 0f) return;
        float cost = Mathf.Max(0f, def.MpCost * (1f + Stats.ManaCostPct / 100f));
        if (Mp < cost)
        {
            Game.I.Notify("法力不足", new Color("#7c9cff"));
            AudioManager.I?.PlaySfx("error", -10f);
            return;
        }
        if (_attackTimer >= 0f || _whirlTimer > 0f || _dashTimer > 0f) return;

        Vector2 aim = aimWorld - Position;
        if (aim.LengthSquared() < 1f) aim = Facing;
        aim = aim.Normalized();
        Mp -= cost;
        _skillCd[index] = def.Cooldown;
        Facing = aim;
        StopPath();
        AttackTarget = null;
        Interact = null;
        if (def.Kind == "active" || def.Kind == "summon")
        {
            Color castCol = Combat.TypeColor(Combat.ParseType(def.DamageType));
            Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.16f,
                new Color(castCol.R, castCol.G, castCol.B, 0.85f), loop: true, fadeOut: 0.22f, endScale: 0.52f);
        }

        if (def.Effect == "whirlwind")
        {
            _whirlTimer = def.Duration > 0f ? def.Duration : 1.4f;
            _whirlTickTimer = 0f;
            _whirlDef = def;
            _whirlLvl = lvl;
            if (_whirlFx != null && IsInstanceValid(_whirlFx)) _whirlFx.QueueFree();
            _whirlFx = Level.SpawnFx("fx/whirlwind.png", Position + new Vector2(0, -10), 6, 6, 13f, 0f, 0.5f, loop: true);
            AudioManager.I?.PlaySfx(string.IsNullOrEmpty(def.Sfx) ? "whirlwind" : def.Sfx, -3f);
            return;
        }

        _animLocked = true;
        _anim = "attack";
        _animTime = 0f;
        _animFrame = -1;
        _attackTimer = 0f;
        _attackHitDone = false;
        _pendingSkill = index;
        _pendingAim = aim;
    }

    private void ExecuteSkill(int index, SkillDef def, int lvl, Vector2 aim)
    {
        var type = Combat.ParseType(def.DamageType);
        switch (def.Effect)
        {
            case "melee_strike": DoMeleeStrike(def, lvl, aim, type); break;
            case "melee_arc": DoMeleeArc(def, lvl, aim, type); break;
            case "leap": DoLeap(def, lvl, aim, type); break;
            case "projectile": DoProjectile(def, lvl, aim, type); break;
            case "beam": DoBeam(def, lvl, aim, type); break;
            case "nova": DoNova(def, lvl, aim, type); break;
            case "ground_aoe": DoGroundAoe(def, lvl, aim, type); break;
            case "teleport": DoTeleport(def, aim); break;
            case "debuff_aoe": DoDebuffAoe(def, aim); break;
            case "summon": DoSummon(def, lvl, aim, type); break;
            case "dash": StartDash(def, lvl, aim); break;
        }
    }

    /// <summary>Development/test helper: executes a skill effect immediately without cost or cooldown.</summary>
    public void RunSkillEffectForTest(SkillDef def, int lvl, Vector2 aimWorld)
    {
        if (def == null) return;
        Vector2 aim = aimWorld - Position;
        if (aim.LengthSquared() < 1f) aim = Facing;
        ExecuteSkill(0, def, Math.Max(1, lvl), aim.Normalized());
    }

    /// <summary>Development/test helper: clears active cast locks so consecutive test casts can run.</summary>
    public void ResetCastStateForTest()
    {
        _attackTimer = -1f;
        _whirlTimer = 0f;
        _dashTimer = 0f;
        _animLocked = false;
        if (_skillCd != null) System.Array.Clear(_skillCd, 0, _skillCd.Length);
    }

    // ------------------------------------------------------------------ item special effects

    /// <summary>Sum of special effect values (optionally filtered by trigger).</summary>
    public float SumSpecial(string effect, string trigger = null)
    {
        if (Stats?.Specials == null) return 0f;
        float total = 0f;
        foreach (var sp in Stats.Specials)
        {
            if (sp == null || sp.Effect != effect) continue;
            if (trigger != null && sp.Trigger != trigger) continue;
            total += sp.Value;
        }
        return total;
    }

    public float SpecialRadius(string effect)
    {
        if (Stats?.Specials == null) return 0f;
        float r = 0f;
        foreach (var sp in Stats.Specials)
        {
            if (sp == null || sp.Effect != effect) continue;
            r = Mathf.Max(r, sp.Radius);
        }
        return r;
    }

    /// <summary>Rolls all triggered specials for the given trigger (onhit/onhurt/onkill) and casts procs.</summary>
    public void TriggerSpecialProcs(string trigger)
    {
        if (_procLock || Stats?.Specials == null || Level == null) return;
        foreach (var sp in Stats.Specials)
        {
            if (sp == null || sp.Trigger != trigger) continue;
            if (sp.Effect != "nova" && sp.Effect != "chain_lightning" && sp.Effect != "heal_pct") continue;
            float chance = Mathf.Clamp(sp.Chance, 0f, 100f);
            if (chance < 100f && !Level.Rng.Chance(chance / 100f)) continue;
            if (sp.Effect == "nova") CastSpecialNova(sp);
            else if (sp.Effect == "chain_lightning") CastChainLightning(sp);
            else CastHealProc(sp);
        }
    }

    /// <summary>Unique special: chain lightning bouncing through up to 3 nearby enemies.</summary>
    private void CastChainLightning(SpecialEffectDef sp)
    {
        if (_procLock || Level == null || Dead) return;
        _procLock = true;
        try
        {
            var dtype = string.IsNullOrEmpty(sp.DamageType) ? DamageType.Lightning : Combat.ParseType(sp.DamageType);
            float baseDmg = sp.Base + sp.PerLevel * Mathf.Max(0, Data.Level - 1);
            float radius = sp.Radius > 0f ? sp.Radius : 110f;
            var targets = Level.EnemiesInRadius(Position, radius);
            targets.Sort((a, b) => a.Position.DistanceSquaredTo(Position).CompareTo(b.Position.DistanceSquaredTo(Position)));
            int hit = 0;
            foreach (var e in targets)
            {
                if (hit >= 3) break;
                if (e == null || !IsInstanceValid(e) || e.Dead) continue;
                float scale = hit == 0 ? 1f : hit == 1 ? 0.8f : 0.62f;
                float dmg = baseDmg * scale * (1f + ElementPct(dtype) / 100f) * (1f + Stats.DamagePct / 100f) * (1f + Stats.DamageMore / 100f);
                ApplyPlayerDamage(e, new DamageInfo { Amount = dmg, Type = dtype, IsCrit = false, IsSkill = true, UsesAr = false, Penetration = Stats.Penetration }, true, allowProc: false);
                hit++;
            }
            Color col = Combat.TypeColor(dtype);
            Level.SpawnNovaFx(DamageType.Lightning, Position + new Vector2(0, -8), 62f);
            Level.SpawnParticles(Position + new Vector2(0, -8), 10, col, 50f, 160f, 0.35f, 2f, 20f);
            Level.FloatingText(Position + new Vector2(0, -44), sp.Name ?? "连锁闪电", col, 12);
            AudioManager.I?.PlaySfx("enemy_cast", -12f, 0.08f);
        }
        finally { _procLock = false; }
    }

    /// <summary>Unique special: heal a percentage of max HP when triggered (e.g. on hurt).</summary>
    private void CastHealProc(SpecialEffectDef sp)
    {
        if (Dead || MaxHp <= 0f) return;
        float heal = MaxHp * Mathf.Clamp(sp.Value, 0f, 50f) / 100f;
        if (heal <= 0f) return;
        Hp = Mathf.Min(MaxHp, Hp + heal);
        if (Level != null)
        {
            Level.FloatingText(Position + new Vector2(0, -36), $"+{heal:0}", UiKit.Green, 12);
            Level.SpawnParticles(Position + new Vector2(0, -10), 10, UiKit.Green, 20f, 70f, 0.6f, 2f, -40f);
            Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.18f, UiKit.Green, loop: true, fadeOut: 0.35f, endScale: 0.7f);
        }
        AudioManager.I?.PlaySfx("potion", -14f, 0.05f);
    }

    private void CastSpecialNova(SpecialEffectDef sp)
    {
        if (_procLock || Level == null || Dead) return;
        _procLock = true;
        try
        {
            var dtype = Combat.ParseType(sp.DamageType);
            float baseDmg = sp.Base + sp.PerLevel * Mathf.Max(0, Data.Level - 1);
            float dmg = baseDmg * (1f + ElementPct(dtype) / 100f) * (1f + Stats.DamagePct / 100f) * (1f + Stats.DamageMore / 100f);
            bool crit = RollCrit();
            if (crit) dmg *= Combat.CritMultiplier(Stats.CritDamage);
            float radius = sp.Radius > 0f ? sp.Radius : 55f;
            var info = new DamageInfo
            {
                Amount = dmg, Type = dtype, IsCrit = crit, IsSkill = true,
                UsesAr = false, Penetration = Stats.Penetration, CrushingChance = 0f,
            };
            foreach (var e in Level.EnemiesInRadius(Position, radius))
            {
                if (e == null || !IsInstanceValid(e) || e.Dead) continue;
                ApplyPlayerDamage(e, info, true, allowProc: false);
            }
            Level.SpawnNovaFx(dtype, Position + new Vector2(0, -6), radius);
            Color col = Combat.TypeColor(dtype);
            Level.FloatingText(Position + new Vector2(0, -44), sp.Name ?? "特效", col, 12);
            AudioManager.I?.PlaySfx("explosion", -11f, 0.1f);
        }
        finally { _procLock = false; }
    }

    private void PlaySkillSfx(SkillDef def, float db = -4f)
    {
        AudioManager.I?.PlaySfx(string.IsNullOrEmpty(def.Sfx) ? "swing" : def.Sfx, db, 0.06f);
    }

    private void DoMeleeArc(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float radius = def.Radius > 0f ? def.Radius : 64f;
        float arc = def.Arc > 0f ? def.Arc : 110f;
        var targets = Level.EnemiesInArc(Position, aim, radius, arc);
        foreach (var e in targets)
        {
            var dmg = CalcSkillDamage(def, lvl, type);
            float dealt = ApplyPlayerDamage(e, dmg, true);
            if (dealt > 0f)
            {
                if (def.Stun > 0f) e.ApplyStun(def.Stun);
                if (def.Knockback > 0f) e.Knockback(def.Knockback, e.Position - Position);
            }
        }
        Color arcTint = type == DamageType.Physical ? Colors.White : Combat.TypeColor(type).Lerp(Colors.White, 0.25f);
        Level.SpawnFx("fx/cleave.png", Position + aim * 12f + new Vector2(0, -10), 4, 4, 16f, aim.Angle(), 0.5f, arcTint);
        if (type != DamageType.Physical)
            Level.SpawnParticles(Position + aim * 24f + new Vector2(0, -10), 6, Combat.TypeColor(type), 20f, 80f, 0.35f, 2f, 30f, aim, 1.4f);
        PlaySkillSfx(def);
    }

    private void DoMeleeStrike(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float radius = def.Radius > 0f ? def.Radius : 60f;
        var targets = Level.EnemiesInArc(Position, aim, radius, 130f);
        if (targets.Count == 0 && AttackTarget != null && IsInstanceValid(AttackTarget) && !AttackTarget.Dead
            && AttackTarget.Position.DistanceTo(Position) <= radius + AttackTarget.Radius)
            targets.Add(AttackTarget);
        // keep a stable order by distance
        for (int i = 0; i < targets.Count; i++)
            for (int j = i + 1; j < targets.Count; j++)
                if (targets[j].Position.DistanceSquaredTo(Position) < targets[i].Position.DistanceSquaredTo(Position))
                    (targets[i], targets[j]) = (targets[j], targets[i]);

        int hits = Math.Max(1, def.Hits);
        bool anyHit = false;
        for (int i = 0; i < hits; i++)
        {
            Enemy target = targets.Count > 0 ? targets[i % targets.Count] : null;
            if (target == null || !IsInstanceValid(target) || target.Dead) continue;
            var dmg = CalcSkillDamage(def, lvl, type);
            float dealt = ApplyPlayerDamage(target, dmg, true);
            if (dealt > 0f)
            {
                anyHit = true;
                if (def.Stun > 0f) target.ApplyStun(def.Stun);
                if (def.Knockback > 0f) target.Knockback(def.Knockback, target.Position - Position);
            }
        }
        if (anyHit)
        {
            if (def.Frenzy)
            {
                _frenzyStacks = Mathf.Min(3, _frenzyStacks + 1);
                _frenzyTime = 4f;
            }
            if (def.DefenseBuffPct > 0f)
            {
                _guardTime = def.Duration > 0f ? def.Duration : 2f;
                _guardPct = def.DefenseBuffPct;
            }
            if (def.DefenseZero)
                _berserkTime = def.Duration > 0f ? def.Duration : 3f;
        }
        Color strikeTint = type == DamageType.Physical ? Colors.White : Combat.TypeColor(type).Lerp(Colors.White, 0.25f);
        Level.SpawnFx("fx/slash.png", Position + aim * 16f + new Vector2(0, -10), 4, 4, 20f, aim.Angle(), 0.45f, strikeTint);
        if (type != DamageType.Physical)
            Level.SpawnParticles(Position + aim * 22f + new Vector2(0, -10), 5, Combat.TypeColor(type), 20f, 70f, 0.32f, 2f, 30f, aim, 1.2f);
        PlaySkillSfx(def, -6f);
    }

    private void DoLeap(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float dist = def.Distance > 0f ? def.Distance : 150f;
        Vector2 dest = Position;
        for (float t = dist; t >= 12f; t -= 10f)
        {
            Vector2 cand = Position + aim * t;
            if (!Level.Map.IsBlockedAt(cand, 8f) && !Level.IsTransitionSealed(Position, cand)) { dest = cand; break; }
        }
        Position = dest;
        Facing = aim;
        float radius = def.Radius > 0f ? def.Radius : 56f;
        foreach (var e in Level.EnemiesInRadius(Position, radius))
        {
            var dmg = CalcSkillDamage(def, lvl, type);
            float dealt = ApplyPlayerDamage(e, dmg, true);
            if (dealt > 0f)
            {
                if (def.Stun > 0f) e.ApplyStun(def.Stun);
                if (def.Knockback > 0f) e.Knockback(def.Knockback, e.Position - Position);
            }
        }
        Level.SpawnNovaFx(DamageType.Physical, Position + new Vector2(0, -6), radius);
        Level.SpawnFx("fx/dust.png", Position + new Vector2(0, 2), 5, 5, 18f, 0f, Mathf.Clamp(radius / 60f, 0.35f, 1.2f));
        Level.SpawnParticles(Position + new Vector2(0, -6), 12, new Color("#c8a070"), 30f, 110f, 0.45f, 2f, 200f);
        Level.Shake(2.5f, 0.2f);
        PlaySkillSfx(def, -3f);
    }

    private void DoProjectile(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        int count = Mathf.Max(1, def.Count) + Mathf.RoundToInt(SumSpecial("extra_projectile", "passive"));
        count = Mathf.Min(count, 12);
        float spreadRad = Mathf.DegToRad(def.Spread);
        string sprite;
        int cols, frames, fps;
        if (!string.IsNullOrEmpty(def.Sprite) && def.Sprite != "fx/bolt.png")
        {
            sprite = def.Sprite;
            cols = 2; frames = 2; fps = 10;
        }
        else if (def.Scale == "weapon")
        {
            // element-infused arrows (fire/cold/poison/magic) get their own orb, physical uses arrows
            sprite = type == DamageType.Physical ? "fx/arrow.png" : Combat.ShotFx(type);
            cols = type == DamageType.Physical ? 1 : 2;
            frames = type == DamageType.Physical ? 1 : 2;
            fps = type == DamageType.Physical ? 1 : 10;
        }
        else
        {
            // element-specific orb (ice shard / spark / toxic / arcane / fireball)
            sprite = Combat.ShotFx(type);
            cols = 2; frames = 2; fps = 10;
        }
        float explodeR = def.Pierce ? 0f : (def.Radius > 0f ? def.Radius : 0f);
        if (def.Scale == "weapon")
        {
            float spRadius = SpecialRadius("explosive_shots");
            if (spRadius > 0f) explodeR = Mathf.Max(explodeR, spRadius);
        }
        float hitR = def.Pierce ? 10f : 6f;
        float speed = def.Speed > 0f ? def.Speed : 240f;
        for (int i = 0; i < count; i++)
        {
            float offset = count == 1 ? 0f : (-spreadRad * 0.5f + spreadRad * i / (count - 1));
            Vector2 dir = aim.Rotated(offset);
            var dmg = CalcSkillDamage(def, lvl, type);
            Vector2 start = Position + dir * 16f + new Vector2(0, -10);
            var pr = Level.SpawnProjectile(start, dir * speed, true, dmg.Amount, dmg.Type, dmg.IsCrit, explodeR, hitR,
                sprite, cols, frames, fps, 2.4f);
            if (pr != null)
            {
                pr.Penetration = dmg.Penetration;
                pr.CrushingChance = dmg.CrushingChance;
                float pierceChance = Stats.PierceChance + SumSpecial("pierce_shots", "passive");
                pr.Pierce = def.Pierce || (pierceChance > 0f && Level.Rng.Chance(Mathf.Clamp(pierceChance, 0f, 100f) / 100f));
                pr.Homing = def.Homing;
                pr.SlowDuration = def.Slow;
                pr.StunDuration = def.Stun;
                pr.UsesAr = def.UsesAr;
            }
        }
        PlaySkillSfx(def, -6f);
    }

    private void DoBeam(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float speed = def.Speed > 0f ? def.Speed : 600f;
        float range = def.Range > 0f ? def.Range : 220f;
        float life = Mathf.Clamp(range / speed, 0.05f, 1.5f);
        var dmg = CalcSkillDamage(def, lvl, type);
        string beamSprite = !string.IsNullOrEmpty(def.Sprite) && def.Sprite != "fx/bolt.png" ? def.Sprite : Combat.ShotFx(type);
        var pr = Level.SpawnProjectile(Position + new Vector2(0, -10) + aim * 12f, aim * speed, true, dmg.Amount, type,
            dmg.IsCrit, 0f, def.Radius > 0f ? def.Radius : 10f, beamSprite, 2, 2, 10f, life);
        if (pr != null)
        {
            pr.Pierce = true;
            pr.Penetration = dmg.Penetration;
            pr.UsesAr = false;
        }
        PlaySkillSfx(def, -5f);
    }

    private void DoNova(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float radius = def.Radius > 0f ? def.Radius : 80f;
        var dmg = CalcSkillDamage(def, lvl, type);
        foreach (var e in Level.EnemiesInRadius(Position, radius))
        {
            float dealt = ApplyPlayerDamage(e, dmg, true);
            if (dealt > 0f && IsInstanceValid(e) && !e.Dead)
            {
                if (def.Slow > 0f) e.ApplySlow(def.Slow);
                if (def.Stun > 0f) e.ApplyStun(def.Stun);
            }
        }
        Level.SpawnNovaFx(type, Position + new Vector2(0, -6), radius);
        Level.Shake(2f, 0.16f);
        PlaySkillSfx(def, -4f);
    }

    private void DoGroundAoe(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        float range = def.Range > 0f ? def.Range : 140f;
        Vector2 target = Position + aim * range;
        if (Level.Map.IsBlockedAt(target, 8f))
        {
            for (float t = range; t >= 10f; t -= 10f)
            {
                Vector2 cand = Position + aim * t;
                if (!Level.Map.IsBlockedAt(cand, 8f)) { target = cand; break; }
            }
        }
        var dmg = CalcSkillDamage(def, lvl, type);
        float tickDamage = def.Burst ? dmg.Amount * 0.25f : dmg.Amount;
        float burstDamage = def.Burst ? dmg.Amount : 0f;
        float radius = def.Radius > 0f ? def.Radius : 48f;
        float duration = def.Duration > 0f ? def.Duration : 4f;
        float tick = def.Tick > 0f ? def.Tick : 0.5f;
        Level.SpawnGroundZone(this, target, radius, duration, tick, tickDamage, burstDamage, type, Stats.Penetration, def.Burst, def.Delay);
        PlaySkillSfx(def, -5f);
    }

    private void DoTeleport(SkillDef def, Vector2 aim)
    {
        float dist = def.Distance > 0f ? def.Distance : 150f;
        Vector2 dest = Position;
        for (float t = dist; t >= 12f; t -= 10f)
        {
            Vector2 cand = Position + aim * t;
            if (!Level.Map.IsBlockedAt(cand, 8f) && !Level.IsTransitionSealed(Position, cand)) { dest = cand; break; }
        }
        Level.SpawnNovaFx(DamageType.Magic, Position + new Vector2(0, -8), 26f);
        Position = dest;
        Facing = aim;
        StopPath();
        Level.SpawnNovaFx(DamageType.Magic, Position + new Vector2(0, -8), 30f);
        PlaySkillSfx(def, -5f);
    }

    private void DoDebuffAoe(SkillDef def, Vector2 aim)
    {
        float radius = def.Radius > 0f ? def.Radius : 130f;
        float synergy = SynergyMult(def);
        foreach (var e in Level.EnemiesInRadius(Position, radius))
        {
            if (e == null || !IsInstanceValid(e) || e.Dead) continue;
            if (def.Fear) e.ApplyFear(def.Duration > 0f ? def.Duration : 3f);
            if (def.Slow > 0f) e.ApplySlow(def.Slow);
            if (def.WeakenPct > 0f)
                e.ApplyWeaken(def.Duration > 0f ? def.Duration : 6f, Mathf.Min(60f, def.WeakenPct * synergy));
            if (def.Stun > 0f) e.ApplyStun(def.Stun);
        }
        Level.SpawnNovaFx(DamageType.Physical, Position + new Vector2(0, -6), radius);
        Level.Shake(2f, 0.15f);
        PlaySkillSfx(def, -3f);
    }

    private void DoSummon(SkillDef def, int lvl, Vector2 aim, DamageType type)
    {
        var dmg = CalcSkillDamage(def, lvl, type);
        Level.SpawnSummon(this, def, dmg.Amount, type, Stats.Penetration);
        DamageType summonFx = string.IsNullOrEmpty(def.SummonKind) || def.SummonKind == "turret" ? DamageType.Fire : DamageType.Magic;
        Level.SpawnNovaFx(summonFx, Position + new Vector2(0, -8), 30f);
        PlaySkillSfx(def, -4f);
    }

    private void StartDash(SkillDef def, int lvl, Vector2 aim)
    {
        _dashDir = aim.LengthSquared() > 0.001f ? aim.Normalized() : Facing;
        _dashTimer = Mathf.Max(0.05f, def.Duration);
        _dashSpeed = def.Speed > 0f ? def.Speed : 420f;
        _dashDef = def;
        _dashLvl = lvl;
        _dashHit.Clear();
        _invulnTimer = _dashTimer + 0.12f;
        _whirlTimer = 0f;
        _animLocked = false;
        Facing = _dashDir;
        StopPath();
        AttackTarget = null;
        Interact = null;
        Level.SpawnNovaFx(DamageType.Cold, Position + new Vector2(0, -8), 26f);
        PlaySkillSfx(def, -4f);
    }

    private void UpdateDash(float dt)
    {
        _dashTimer -= dt;
        _movedThisFrame = true;
        Facing = _dashDir;
        bool moved = TryMove(_dashDir * _dashSpeed * dt);
        if (_dashDef != null)
        {
            var dmg = CalcSkillDamage(_dashDef, _dashLvl, DamageType.Cold);
            foreach (var e in Level.EnemiesInRadius(Position, _dashDef.Radius))
            {
                if (e == null || !IsInstanceValid(e) || e.Dead || _dashHit.Contains(e)) continue;
                _dashHit.Add(e);
                ApplyPlayerDamage(e, dmg, true);
            }
        }
        Level.SpawnParticles(Position + new Vector2(0, -8), 2, new Color("#8ad8ff"), 8f, 36f, 0.35f, 2f, -20f);
        if (!moved || _dashTimer <= 0f)
        {
            _dashTimer = 0f;
            _dashDef = null;
            _dashHit.Clear();
        }
    }

    public float ApplyPlayerDamage(Enemy e, DamageInfo dmg, bool isSkill, bool allowProc = true)
    {
        if (e == null || !IsInstanceValid(e) || e.Dead) return 0f;
        // 暗黑2 命中判定：普攻/物理武器技能需要过 AR vs 防御；法术自动命中
        if (dmg.UsesAr && !e.RollHitFromPlayer(this))
        {
            Level.FloatingText(e.Position + new Vector2(0, -e.Def.Size * 16f), "未命中", UiKit.Muted, 12);
            return 0f;
        }
        float dealt = e.TakeDamage(dmg.Amount, dmg.Type, this, dmg.IsCrit, isSkill, dmg.Penetration, dmg.CrushingChance);
        if (dealt > 0f)
        {
            if (Stats.LifeLeech > 0f) Hp = Mathf.Min(MaxHp, Hp + dealt * Stats.LifeLeech / 100f);
            if (Stats.ManaLeech > 0f) Mp = Mathf.Min(MaxMp, Mp + dealt * Stats.ManaLeech / 100f);
            if (Stats.StunChance > 0f && dmg.Type == DamageType.Physical && IsInstanceValid(e) && !e.Dead
                && Level.Rng.Chance(Stats.StunChance / 100f))
                e.ApplyStun(0.7f);
            if (allowProc) TriggerSpecialProcs("onhit");
        }
        return dealt;
    }

    /// <summary>Passive avoidance (Dodge / Avoid / Evade) rolled before block.</summary>
    private bool RollAvoid(float baseChance)
    {
        float chance = baseChance + (_movedThisFrame ? Stats.EvadeChance : 0f);
        if (chance <= 0f || Level == null || Level.Rng == null) return false;
        if (Level.Rng.Chance(Mathf.Clamp(chance, 0f, 75f) / 100f))
        {
            Level.FloatingText(Position + new Vector2(0, -32), "闪避", new Color("#9ad0ff"), 12);
            return true;
        }
        return false;
    }

    public bool TryAvoidMelee() => Stats != null && RollAvoid(Stats.DodgeChance);
    public bool TryAvoidProjectile() => Stats != null && RollAvoid(Stats.AvoidChance);

    /// <summary>暗黑2 格挡：副手有盾时按格挡几率完全抵消一次攻击。</summary>
    public bool TryBlock()
    {
        if (Dead || Stats == null || Stats.BlockChance <= 0f) return false;
        if (Level == null || Level.Rng == null) return false;
        if (Level.Rng.Chance(Stats.BlockChance / 100f))
        {
            Level.FloatingText(Position + new Vector2(0, -32), "格挡", new Color("#e8e0cc"), 12);
            AudioManager.I?.PlaySfx("equip", -8f, 0.1f);
            return true;
        }
        return false;
    }

    /// <summary>QoL: automatically drinks a potion when HP falls to 30% or below (toggle in Settings).</summary>
    public bool TryAutoPotion()
    {
        if (!GameSettings.AutoPotion || _potionCd > 0f || Dead || Data == null || Data.Potions <= 0 || MaxHp <= 0f || Hp <= 0f) return false;
        if (Hp / MaxHp > 0.30f) return false;
        DrinkPotion();
        return true;
    }

    public void DrinkPotion()
    {
        if (Dead || _potionCd > 0f) return;
        if (Data.Potions <= 0)
        {
            Game.I.Notify("没有药水了", UiKit.Muted);
            AudioManager.I?.PlaySfx("error", -10f);
            return;
        }
        if (Hp >= MaxHp - 0.5f) return;
        Data.Potions--;
        float heal = MaxHp * 0.45f;
        Hp = Mathf.Min(MaxHp, Hp + heal);
        Mp = Mathf.Min(MaxMp, Mp + MaxMp * 0.15f);
        _potionCd = 1.0f;
        AudioManager.I?.PlaySfx("potion", -4f);
        Level.FloatingText(Position + new Vector2(0, -32), $"+{Mathf.RoundToInt(heal)}", UiKit.Green, 12);
        Level.SpawnParticles(Position + new Vector2(0, -12), 10, new Color("#7ae06a"), 20f, 60f, 0.7f, 2f, -40f);
    }

    // ------------------------------------------------------------------ damage & progression

    public void TakeDamage(float amount, DamageType type, int attackerLevel)
    {
        if (Dead || _invulnTimer > 0f) return;
        var resist = new float[Combat.TypeCount];
        resist[(int)DamageType.Physical] = Stats.PhysicalRes;
        resist[(int)DamageType.Fire] = Stats.ResFire;
        resist[(int)DamageType.Cold] = Stats.ResCold;
        resist[(int)DamageType.Lightning] = Stats.ResLightning;
        resist[(int)DamageType.Poison] = Stats.ResPoison;
        resist[(int)DamageType.Magic] = Stats.ResMagic;
        float final = Combat.MitigateDamage(amount, type, resist, 0f, playerTarget: true);
        if (final <= 0f) return;
        // Energy Shield aura: absorb part of the damage with mana
        if (Stats.ManaAbsorbPct > 0f && Mp > 0f)
        {
            float absorb = Mathf.Min(Mp, final * Stats.ManaAbsorbPct / 100f);
            Mp -= absorb;
            final -= absorb;
            if (final <= 0.01f)
            {
                Level.FloatingText(Position + new Vector2(0, -32), "护盾吸收", new Color("#7c9cff"), 12);
                return;
            }
            final = Mathf.Max(1f, Mathf.Round(final));
        }
        Hp -= final;
        _flash = 1f;
        if (type == DamageType.Fire)
        {
            _burnTime = Mathf.Max(_burnTime, 3f);
            _burnDps = Mathf.Max(_burnDps, final * 0.07f);
        }
        else if (type == DamageType.Poison)
        {
            _poisonTime = Mathf.Max(_poisonTime, 4f);
            _poisonDps = Mathf.Max(_poisonDps, final * 0.08f);
        }
        else if (type == DamageType.Cold)
        {
            _chillTime = 2f;
        }
        AudioManager.I?.PlaySfx("hurt", -5f, 0.08f);
        TriggerSpecialProcs("onhurt");
        bool heavy = final >= Mathf.Max(8f, MaxHp * 0.12f);
        Level.FloatingText(Position + new Vector2(0, -32), $"-{Mathf.RoundToInt(final)}", heavy ? new Color("#ff9a3c") : new Color("#ff5a4a"), 12, heavy);
        Level.Blood(Position + new Vector2(0, -12), new Color("#c22b2b"), heavy ? 9 : 5);
        Level.Shake(heavy ? 4f : 2.5f, heavy ? 0.22f : 0.15f);
        if (heavy)
            Level.SpawnFx("fx/hit.png", Position + new Vector2(0, -12), 4, 4, 20f, 0f, 0.5f, new Color("#ff7a4a"));
        if (Hp <= 0f)
        {
            Hp = 0f;
            Die();
        }
    }

    /// <summary>Revives the hero in place in the persistent world (death retry, no level reload).</summary>
    public void Revive()
    {
        Dead = false;
        _deathTimer = 0f;
        _deathReported = false;
        _potionCd = 0f;
        _invulnTimer = 0f;
        Modulate = Colors.White;
        Hp = MaxHp;
        Mp = MaxMp;
        // Open-world death retry reuses this same Player node: clear all combat timers/animations
        // frozen while dead so a pre-death swing/cast does not fire on revive.
        _attackTimer = -1f;
        _attackCd = 0f;
        _attackHitDone = false;
        _pendingSkill = -1;
        _animLocked = false;
        _anim = "idle";
        _animTime = 0f;
        _animFrame = -1;
        _whirlTimer = 0f;
        _whirlTickTimer = 0f;
        _whirlDef = null;
        if (_whirlFx != null && IsInstanceValid(_whirlFx)) { _whirlFx.QueueFree(); _whirlFx = null; }
        _dashTimer = 0f;
        _dashDef = null;
        _dashHit.Clear();
        _frenzyStacks = 0;
        _frenzyTime = 0f;
        _guardTime = 0f;
        _guardPct = 0f;
        _berserkTime = 0f;
        _interactRepathCd = 0f;
        _interactPathFails = 0;
        _flash = 0f;
        _flashMat?.SetShaderParameter("flash", 0f);
        ClearStatuses();
        StopPath();
        AttackTarget = null;
        Interact = null;
    }

    private void Die()
    {
        Dead = true;
        _deathTimer = 0f;
        StopPath();
        AttackTarget = null;
        Interact = null;
        if (_whirlFx != null && IsInstanceValid(_whirlFx))
        {
            _whirlFx.QueueFree();
            _whirlFx = null;
        }
        _whirlTimer = 0f;
        _dashTimer = 0f;
        _invulnTimer = 0f;
        _dashHit.Clear();
        _attackTimer = -1f;
        _pendingSkill = -1;
        _attackHitDone = false;
        _animLocked = false;
        ClearStatuses();
        Level.Blood(Position + new Vector2(0, -12), new Color("#8a1a1e"), 18);
    }

    public void ApplyPoison(float dps, float duration)
    {
        if (Dead) return;
        _poisonTime = Mathf.Max(_poisonTime, duration);
        _poisonDps = Mathf.Max(_poisonDps, dps);
    }

    public void ClearStatuses()
    {
        _burnTime = _poisonTime = _chillTime = 0f;
        _burnDps = _poisonDps = 0f;
        _burnTick = 0.5f;
        _poisonTick = 0.6f;
    }

    /// <summary>Applies damage over time. Returns true if the player died.</summary>
    private bool UpdateStatus(float dt)
    {
        if (_chillTime > 0f) _chillTime -= dt;
        // Damage over time ignores the froststep invulnerability window.
        bool immune = _invulnTimer > 0f;
        if (_burnTime > 0f)
        {
            _burnTime -= dt;
            _burnTick -= dt;
            if (_burnTick <= 0f)
            {
                _burnTick = 0.5f;
                if (!immune)
                {
                    float dmg = Mathf.Max(1f, Mathf.Round(_burnDps * 0.5f));
                    Hp -= dmg;
                    Level.FloatingText(Position + new Vector2(0, -34), $"-{dmg:0}", new Color("#ff9a3c"), 12);
                    Level.SpawnParticles(Position + new Vector2(0, -12), 2, new Color("#ff7a20"), 10f, 40f, 0.4f, 2f, -70f);
                    if (Hp <= 0f)
                    {
                        Hp = 0f;
                        Die();
                        return true;
                    }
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
                if (!immune)
                {
                    float dmg = Mathf.Max(1f, Mathf.Round(_poisonDps * 0.6f));
                    Hp -= dmg;
                    Level.FloatingText(Position + new Vector2(0, -34), $"-{dmg:0}", new Color("#9ae05a"), 12);
                    if (Hp <= 0f)
                    {
                        Hp = 0f;
                        Die();
                        return true;
                    }
                }
            }
        }
        else _poisonTick = 0.6f;
        return false;
    }

    public void GainXp(int amount)
    {
        if (amount <= 0) return;
        Data.Xp += amount;
        int guard = 0;
        while (Data.Xp >= SaveData.XpToNext(Data.Level) && guard++ < 20)
        {
            Data.Xp -= SaveData.XpToNext(Data.Level);
            Data.Level++;
            Data.StatPoints += 5;
            Data.SkillPoints += 1;
            RecalcStats(full: true);
            AudioManager.I?.PlaySfx("levelup", -2f);
            Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -10), 1, 1, 1f, 0f, 0.25f, UiKit.Gold, loop: true, fadeOut: 0.7f, endScale: 1.3f);
            Level.FloatingText(Position + new Vector2(0, -42), "升级！", UiKit.Gold, 24);
            Game.I.Notify($"等级提升至 {Data.Level} 级！获得 5 点属性点与 1 点技能点。", UiKit.Gold);
            Story.OnLevelUp(Data.Level);
        }
    }

    // ------------------------------------------------------------------ input

    public override void _UnhandledInput(InputEvent @event)
    {
        if (Game.I == null || !Game.I.InGame || Game.I.Level != Level || Dead) return;
        if (Game.I.Ui == null || Game.I.Ui.IsModalOpen || Game.I.Ui.MenuVisible) return;
        if (@event is InputEventKey k && k.Pressed && !k.Echo)
        {
            var aim = GetGlobalMousePosition();
            Key key = k.PhysicalKeycode != Key.None ? k.PhysicalKeycode : k.Keycode;
            string keyStr = DataRegistry.KeyToString(key);
            if (keyStr != null)
            {
                int skillIdx = DataRegistry.ActiveIndexForKey(Data.ClassId, keyStr);
                if (skillIdx >= 0)
                {
                    TryCastSkill(skillIdx, aim);
                    return;
                }
            }
            if (key == Key.Q) DrinkPotion();
        }
    }
}
