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

    public float MoveSpeed => 98f * Stats.MoveSpeed / 100f * (_chillTime > 0f ? 0.8f : 1f);

    public override void _Ready()
    {
        DataRegistry.EnsureLoaded();
        // Cooldown slots are sized from the skill table so adding skills to data/skills.json
        // does not silently break casting beyond index 3.
        _skillCd = new float[Math.Max(1, DataRegistry.Skills.Count)];
        _meta = DataRegistry.Actors["hero"];
        _cell = _meta.Cell;
        _sheet = HeroSprite.Get(Data);

        _shadow = new Sprite2D { Texture = UiKit.Tex("fx/shadow.png") };
        AddChild(_shadow);

        _sprite = new Sprite2D
        {
            Texture = _sheet,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, _cell, _cell),
            Offset = new Vector2(0, -(_cell / 2 - 2)),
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

    public void RecalcStats(bool full)
    {
        float oldMaxHp = MaxHp, oldMaxMp = MaxMp;
        Stats = Data.ComputeStats();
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
    public float AttackInterval => Mathf.Max(0.2f, 1f / Mathf.Max(0.2f, Stats.WeaponAps * (1f + Stats.AttackSpeed / 100f)));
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
        _invulnTimer = Mathf.Max(0f, _invulnTimer - dt);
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
                StopPath();
                act?.Invoke();
            }
            else if (!_hasMoveTarget && !busy)
            {
                MoveTo(_interactPos, clearInteract: false);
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
                var dmg = CalcPhysicalSkill(_whirlDef, _whirlLvl, 0.7f);
                foreach (var e in Level.EnemiesInRadius(Position, _whirlDef.Radius))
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
        Level.SpawnFx("fx/slash.png", Position + dir * 16f + new Vector2(0, -10), 4, 4, 20f, dir.Angle(), 0.9f);
    }

    private float RollWeapon() => Level.Rng.Range(Stats.WeaponMin, Stats.WeaponMax);

    /// <summary>防御值（暗黑2 Defense）：供敌人命中判定使用。</summary>
    public float Defense => Stats != null ? Stats.Armor : 0f;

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
    {
        float dmg = (def.Base + def.PerLevel * (lvl - 1)) + RollWeapon() * weaponCoeff;
        dmg *= WeaponStatMultiplier() * (1f + Stats.DamagePct / 100f);
        ApplyCritAndMore(ref dmg);
        bool crit = RollCrit();
        if (crit) dmg *= Combat.CritMultiplier(Stats.CritDamage);
        return new DamageInfo
        {
            Amount = dmg,
            Type = DamageType.Physical,
            IsCrit = crit,
            IsSkill = true,
            UsesAr = true,
            Penetration = Stats.Penetration,
            CrushingChance = Stats.CrushingBlow,
        };
    }

    public DamageInfo CalcSpellSkill(SkillDef def, int lvl, DamageType type = DamageType.Fire)
    {
        float dmg = (def.Base + def.PerLevel * (lvl - 1) + Stats.SpellPower) * (1f + Stats.Energy * 0.012f) * (1f + Stats.DamagePct / 100f);
        ApplyCritAndMore(ref dmg);
        bool crit = RollCrit();
        if (crit) dmg *= Combat.CritMultiplier(Stats.CritDamage);
        return new DamageInfo
        {
            Amount = dmg,
            Type = type,
            IsCrit = crit,
            IsSkill = true,
            UsesAr = false,
            Penetration = Stats.Penetration,
            CrushingChance = 0f, // 压碎打击仅物理命中触发
        };
    }

    public void TryCastSkill(int index, Vector2 aimWorld)
    {
        if (Dead || index < 0 || index >= DataRegistry.Skills.Count) return;
        var def = DataRegistry.Skills[index];
        int lvl = Data.SkillLevel(def.Id);
        if (lvl <= 0)
        {
            Game.I.Notify($"{def.Name} 尚未解锁（{def.UnlockLevel} 级解锁）", UiKit.Muted);
            AudioManager.I?.PlaySfx("error", -8f);
            return;
        }
        if (index < 0 || index >= _skillCd.Length) return;
        if (_skillCd[index] > 0f) return;
        if (Mp < def.MpCost)
        {
            Game.I.Notify("法力不足", new Color("#7c9cff"));
            AudioManager.I?.PlaySfx("error", -10f);
            return;
        }
        if (_attackTimer >= 0f || _whirlTimer > 0f || _dashTimer > 0f) return;

        Vector2 aim = aimWorld - Position;
        if (aim.LengthSquared() < 1f) aim = Facing;
        aim = aim.Normalized();
        Mp -= def.MpCost;
        _skillCd[index] = def.Cooldown;
        Facing = aim;
        StopPath();
        AttackTarget = null;
        Interact = null;

        if (def.Type == "dash")
        {
            StartDash(def, lvl, aim);
            return;
        }

        if (def.Type == "whirlwind")
        {
            _whirlTimer = def.Duration;
            _whirlTickTimer = 0f;
            _whirlDef = def;
            _whirlLvl = lvl;
            if (_whirlFx != null && IsInstanceValid(_whirlFx)) _whirlFx.QueueFree();
            _whirlFx = Level.SpawnFx("fx/whirlwind.png", Position + new Vector2(0, -10), 6, 6, 13f, 0f, 1f, loop: true);
            AudioManager.I?.PlaySfx(def.Sfx, -3f);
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
        switch (def.Type)
        {
            case "melee_arc":
            {
                var dmg = CalcPhysicalSkill(def, lvl, 1.0f);
                foreach (var e in Level.EnemiesInArc(Position, aim, def.Radius, def.Arc))
                    ApplyPlayerDamage(e, dmg, isSkill: true);
                Level.SpawnFx("fx/cleave.png", Position + aim * 12f + new Vector2(0, -10), 4, 4, 16f, aim.Angle(), 1f);
                AudioManager.I?.PlaySfx(def.Sfx, -3f);
                break;
            }
            case "projectile":
            {
                var dmg = CalcSpellSkill(def, lvl);
                Vector2 start = Position + aim * 16f + new Vector2(0, -10);
                Level.SpawnProjectile(start, aim * def.Speed, true, dmg.Amount, dmg.Type, dmg.IsCrit, def.Radius, 7f, "fx/fireball.png", 2, 2, 10f, 2.5f);
                AudioManager.I?.PlaySfx(def.Sfx, -4f);
                break;
            }
        }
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
        Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -8), 1, 1, 1f, 0f, 0.45f, new Color("#7ad7ff"), loop: true, fadeOut: 0.3f, endScale: 1.6f);
        AudioManager.I?.PlaySfx(def.Sfx, -4f);
    }

    private void UpdateDash(float dt)
    {
        _dashTimer -= dt;
        _movedThisFrame = true;
        Facing = _dashDir;
        bool moved = TryMove(_dashDir * _dashSpeed * dt);
        if (_dashDef != null)
        {
            var dmg = CalcSpellSkill(_dashDef, _dashLvl, DamageType.Cold);
            foreach (var e in Level.EnemiesInRadius(Position, _dashDef.Radius))
            {
                if (e == null || !IsInstanceValid(e) || e.Dead || _dashHit.Contains(e)) continue;
                _dashHit.Add(e);
                ApplyPlayerDamage(e, dmg, isSkill: true);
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

    public void ApplyPlayerDamage(Enemy e, DamageInfo dmg, bool isSkill)
    {
        if (e == null || !IsInstanceValid(e) || e.Dead) return;
        // 暗黑2 命中判定：普攻/物理技能需要过 AR vs 防御；法术自动命中
        if (dmg.UsesAr && !e.RollHitFromPlayer(this))
        {
            Level.FloatingText(e.Position + new Vector2(0, -e.Def.Size * 16f), "未命中", UiKit.Muted, 12);
            return;
        }
        float dealt = e.TakeDamage(dmg.Amount, dmg.Type, this, dmg.IsCrit, isSkill, dmg.Penetration, dmg.CrushingChance);
        if (dealt > 0f)
        {
            if (Stats.LifeLeech > 0f) Hp = Mathf.Min(MaxHp, Hp + dealt * Stats.LifeLeech / 100f);
            if (Stats.ManaLeech > 0f) Mp = Mathf.Min(MaxMp, Mp + dealt * Stats.ManaLeech / 100f);
        }
    }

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
        Level.FloatingText(Position + new Vector2(0, -32), $"-{Mathf.RoundToInt(final)}", new Color("#ff5a4a"), 12);
        Level.Blood(Position + new Vector2(0, -12), new Color("#c22b2b"), 5);
        Level.Shake(2.5f, 0.15f);
        if (Hp <= 0f)
        {
            Hp = 0f;
            Die();
        }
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
            Level.SpawnFx("fx/ring.png", Position + new Vector2(0, -10), 1, 1, 1f, 0f, 0.5f, UiKit.Gold, loop: true, fadeOut: 0.7f, endScale: 2.6f);
            Level.FloatingText(Position + new Vector2(0, -42), "升级！", UiKit.Gold, 24);
            Game.I.Notify($"等级提升至 {Data.Level} 级！获得 5 点属性点与 1 点技能点。", UiKit.Gold);
            foreach (var def in DataRegistry.Skills)
            {
                if (def.UnlockLevel == Data.Level && Data.SkillLevel(def.Id) == 0)
                {
                    Data.Skills[def.Id] = 1;
                    Game.I.Notify($"解锁新技能：{def.Name}！", UiKit.Gold);
                }
            }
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
            if (DataRegistry.SkillIndexByKey.TryGetValue(key, out int skillIdx))
            {
                TryCastSkill(skillIdx, aim);
                return;
            }
            if (key == Key.Q) DrinkPotion();
        }
    }
}
