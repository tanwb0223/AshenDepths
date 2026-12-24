using System.Collections.Generic;
using Godot;

namespace AshenDepths;

/// <summary>Projectile for all ranged skills (arrows, bolts, fireballs, orbs) and enemy shots.</summary>
public partial class Projectile : Node2D
{
    public Level Level;
    public Vector2 Velocity;
    public bool FromPlayer;
    public float Damage;
    public DamageType Type = DamageType.Physical;
    public bool Crit;
    public float ExplodeRadius;
    public float HitRadius = 6f;
    public string SpritePath = "fx/fireball.png";
    public int Cols = 1;
    public int Frames = 1;
    public float Fps = 10f;
    public float Life = 3f;
    // skill-tree extensions
    public float Penetration;
    public bool Pierce;
    public bool Homing;
    public bool UsesAr;
    public float SlowDuration;
    public float StunDuration;

    private Sprite2D _sprite;
    private float _animTime;
    private int _frame = -1;
    private float _cellW, _cellH;
    private float _trailTimer;
    private readonly HashSet<Enemy> _hitEnemies = new();

    public override void _Ready()
    {
        Cols = Mathf.Max(1, Cols);
        Frames = Mathf.Max(1, Frames);
        var tex = UiKit.Tex(SpritePath);
        int rows = Mathf.Max(1, (Frames + Cols - 1) / Cols);
        _cellW = tex.GetWidth() / (float)Cols;
        _cellH = tex.GetHeight() / (float)rows;
        _sprite = new Sprite2D
        {
            Texture = tex,
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, _cellW, _cellH),
        };
        AddChild(_sprite);
        if (Type == DamageType.Cold) _sprite.Modulate = new Color(0.62f, 0.86f, 1.25f);
        else if (Type == DamageType.Lightning) _sprite.Modulate = new Color(1.25f, 1.12f, 0.55f);
        else if (Type == DamageType.Fire) _sprite.Modulate = new Color(1.2f, 0.9f, 0.75f);
        else if (Type == DamageType.Poison) _sprite.Modulate = new Color(0.78f, 1.15f, 0.7f);
        else if (Type == DamageType.Magic) _sprite.Modulate = new Color(1.1f, 0.82f, 1.22f);
        Rotation = Velocity.Angle();
        if (SpritePath.Contains("bolt") || SpritePath.Contains("fireball"))
        {
            Color glowCol;
            if (!SpritePath.Contains("bolt")) glowCol = new Color(1f, 0.6f, 0.25f, 0.55f);
            else if (Type == DamageType.Cold) glowCol = new Color(0.45f, 0.75f, 1f, 0.55f);
            else if (Type == DamageType.Lightning) glowCol = new Color(1f, 0.9f, 0.35f, 0.55f);
            else if (Type == DamageType.Fire) glowCol = new Color(1f, 0.55f, 0.2f, 0.55f);
            else if (Type == DamageType.Poison) glowCol = new Color(0.5f, 0.9f, 0.35f, 0.5f);
            else glowCol = new Color(0.7f, 0.45f, 1f, 0.5f);
            var glow = new Sprite2D
            {
                Texture = UiKit.Tex("fx/glow.png"),
                Modulate = glowCol,
                Scale = Vector2.One * (ExplodeRadius > 0f ? 0.7f : 0.45f),
                ZIndex = -1,
            };
            AddChild(glow);
        }
    }

    public override void _Process(double delta)
    {
        if (_sprite == null) return;
        float dt = (float)delta;
        _animTime += dt;
        Life -= dt;

        // homing: steer toward the nearest enemy
        if (Homing && FromPlayer && Velocity.LengthSquared() > 1f)
        {
            var near = Level.GetNearestEnemy(Position, 260f);
            if (near != null)
            {
                Vector2 want = (near.Position + new Vector2(0, -8f * near.Def.Size) - Position);
                if (want.LengthSquared() > 1f)
                {
                    want = want.Normalized() * Velocity.Length();
                    Velocity = Velocity.Lerp(want, Mathf.Min(1f, 6f * dt));
                    Rotation = Velocity.Angle();
                }
            }
        }

        int f = (int)(_animTime * Fps) % Mathf.Max(1, Frames);
        if (f != _frame)
        {
            _frame = f;
            _sprite.RegionRect = new Rect2((f % Cols) * _cellW, (f / Cols) * _cellH, _cellW, _cellH);
        }
        Position += Velocity * dt;

        if (SpritePath.Contains("fireball") || Type == DamageType.Fire || Type == DamageType.Cold)
        {
            _trailTimer -= dt;
            if (_trailTimer <= 0f)
            {
                _trailTimer = 0.04f;
                Color tc = Type switch
                {
                    DamageType.Cold => new Color("#8ad8ff"),
                    DamageType.Fire => new Color("#ff8a2a"),
                    _ => new Color("#ff8a2a"),
                };
                Level.SpawnParticles(Position, 1, tc, 4f, 18f, 0.35f, 2f, -30f);
            }
        }

        if (Life <= 0f)
        {
            QueueFree();
            return;
        }
        if (Level.Map.IsBlockedAt(Position, 3f))
        {
            Impact(null);
            return;
        }
        if (FromPlayer)
        {
            foreach (var e in Level.Enemies)
            {
                if (!IsInstanceValid(e) || e.Dead) continue;
                if (_hitEnemies.Contains(e)) continue;
                Vector2 body = e.Position + new Vector2(0, -10f * e.Def.Size);
                if (body.DistanceTo(Position) <= e.Radius + HitRadius + 5f)
                {
                    if (Pierce && ExplodeRadius <= 0f)
                    {
                        ApplyHit(e);
                        _hitEnemies.Add(e);
                        if (_hitEnemies.Count >= 10) { QueueFree(); return; }
                    }
                    else
                    {
                        Impact(e);
                        return;
                    }
                }
            }
        }
        else
        {
            var p = Level.Player;
            if (p != null && IsInstanceValid(p) && !p.Dead && (p.Position + new Vector2(0, -9)).DistanceTo(Position) <= 11f + HitRadius)
            {
                if (p.TryAvoidProjectile())
                {
                    QueueFree();
                    return;
                }
                Impact(null);
                return;
            }
        }
    }

    private void ApplyHit(Enemy e)
    {
        var player = Level.Player;
        if (e == null || !IsInstanceValid(e) || e.Dead) return;
        player?.ApplyPlayerDamage(e, new DamageInfo
        {
            Amount = Damage,
            Type = Type,
            IsCrit = Crit,
            IsSkill = true,
            UsesAr = UsesAr,
            Penetration = Penetration,
        }, true);
        if (SlowDuration > 0f && IsInstanceValid(e) && !e.Dead) e.ApplySlow(SlowDuration);
        if (StunDuration > 0f && IsInstanceValid(e) && !e.Dead) e.ApplyStun(StunDuration);
    }

    private void Impact(Enemy target)
    {
        if (FromPlayer)
        {
            var player = Level.Player;
            if (ExplodeRadius > 0f)
            {
                var list = Level.EnemiesInRadius(Position, ExplodeRadius);
                if (target != null && IsInstanceValid(target) && !target.Dead && !list.Contains(target)) list.Add(target);
                foreach (var e in list)
                {
                    player?.ApplyPlayerDamage(e, new DamageInfo
                    {
                        Amount = Damage, Type = Type, IsCrit = Crit, IsSkill = true,
                        UsesAr = UsesAr, Penetration = Penetration,
                    }, true);
                    if (IsInstanceValid(e) && !e.Dead)
                    {
                        if (SlowDuration > 0f) e.ApplySlow(SlowDuration);
                        if (StunDuration > 0f) e.ApplyStun(StunDuration);
                    }
                }
                Level.SpawnFx("fx/explosion.png", Position, 6, 6, 18f, 0f, 1f);
                Level.SpawnParticles(Position, 14, Combat.TypeColor(Type), 40f, 140f, 0.45f, 2.5f, 60f);
                AudioManager.I?.PlaySfx("explosion", -5f, 0.08f);
                Level.Shake(2.5f, 0.18f);
            }
            else
            {
                if (target != null && IsInstanceValid(target) && !target.Dead)
                    ApplyHit(target);
                Level.SpawnFx("fx/hit.png", Position, 4, 4, 20f, 0f, 0.8f);
            }
        }
        else
        {
            var p = Level.Player;
            if (p != null && IsInstanceValid(p) && !p.Dead && !p.TryBlock())
            {
                p.TakeDamage(Damage, Type, Level.Depth);
                Level.SpawnFx("fx/hit.png", Position, 4, 4, 20f, 0f, 0.8f);
            }
        }
        QueueFree();
    }
}
