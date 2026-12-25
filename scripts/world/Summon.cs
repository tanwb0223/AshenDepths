using Godot;

namespace AshenDepths;

/// <summary>
/// Skill summon: turret (Hydra: stationary, fires projectiles) or ally
/// (Valkyrie: moves toward enemies and melee-strikes with the owner's damage pipeline).
/// </summary>
public partial class Summon : Node2D
{
    public Level Level;
    public Player Caster;
    public string Kind = "turret"; // turret | ally
    public string SkillId = "";
    public float Damage;
    public DamageType Type = DamageType.Fire;
    public float Penetration;
    public float AttackInterval = 0.8f;
    public float Range = 240f;
    public float Speed = 110f;
    public float Life = 15f;
    public string ProjectileSprite = "fx/fireball.png";

    private float _attackTimer;
    private float _lifeMax;
    private Vector2 _facing = Vector2.Down;
    private Sprite2D _sprite;
    private DrawNode _bar;
    private float _pulse;

    public override void _Ready()
    {
        _lifeMax = Mathf.Max(0.1f, Life);
        _attackTimer = 0.2f;
        string texPath = Kind == "ally" ? "actors/hero.png" : "actors/shaman.png";
        _sprite = new Sprite2D
        {
            Texture = UiKit.Tex(texPath),
            RegionEnabled = true,
            RegionRect = new Rect2(0, 0, 64, 64),
            Offset = new Vector2(0, -28),
            Scale = Vector2.One * 0.5f,
            Modulate = Kind == "ally" ? new Color(1.15f, 1.05f, 0.75f) : new Color(1.25f, 0.75f, 0.5f),
        };
        AddChild(_sprite);
        _bar = new DrawNode { OnDraw = DrawBar, ZIndex = 4 };
        AddChild(_bar);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (Caster == null || !IsInstanceValid(Caster) || Caster.Dead || Level == null || !IsInstanceValid(Level))
        {
            QueueFree();
            return;
        }
        Life -= dt;
        if (Life <= 0f)
        {
            Level.SpawnParticles(Position + new Vector2(0, -8), 8, new Color("#9a6ad8"), 20f, 60f, 0.5f, 2f, -25f);
            QueueFree();
            return;
        }
        _pulse += dt;
        _attackTimer -= dt;

        var target = Level.GetNearestEnemy(Position, Range);
        if (target != null && IsInstanceValid(target) && !target.Dead)
        {
            Vector2 to = target.Position - Position;
            if (to.LengthSquared() > 0.01f) _facing = to.Normalized();
            if (Kind == "turret")
            {
                if (_attackTimer <= 0f)
                {
                    _attackTimer = Mathf.Max(0.2f, AttackInterval);
                    Vector2 start = Position + new Vector2(0, -10) + _facing * 10f;
                    var p = Level.SpawnProjectile(start, _facing * 230f, true, Damage, Type, false, 0f, 5f,
                        ProjectileSprite, ProjectileSprite.Contains("fireball") ? 2 : 2, 2, 10f, 1.8f);
                    if (p != null) p.Penetration = Penetration;
                    AudioManager.I?.PlaySfx("fire_cast", -12f, 0.08f);
                }
            }
            else // ally
            {
                float dist = Position.DistanceTo(target.Position);
                if (dist > 40f)
                {
                    Vector2 dir = to.Normalized();
                    Vector2 step = dir * Speed * dt;
                    Vector2 np = Position + step;
                    if (!Level.Map.IsBlockedAt(np, 7f)) Position = np;
                    else
                    {
                        Vector2 px = Position + new Vector2(step.X, 0);
                        if (!Level.Map.IsBlockedAt(px, 7f)) Position = px;
                        else
                        {
                            Vector2 py = Position + new Vector2(0, step.Y);
                            if (!Level.Map.IsBlockedAt(py, 7f)) Position = py;
                        }
                    }
                }
                else if (_attackTimer <= 0f)
                {
                    _attackTimer = Mathf.Max(0.2f, AttackInterval);
                    Caster.ApplyPlayerDamage(target, new DamageInfo
                    {
                        Amount = Damage, Type = Type, IsSkill = true, UsesAr = false, Penetration = Penetration,
                    }, true);
                    Level.SpawnFx("fx/slash.png", target.Position + new Vector2(0, -10), 4, 4, 20f, _facing.Angle(), 0.4f);
                }
            }
        }

        _sprite.FlipH = _facing.X < 0f;
        _bar?.QueueRedraw();
    }

    private void DrawBar(DrawNode d)
    {
        float frac = Mathf.Clamp(Life / _lifeMax, 0f, 1f);
        float w = 22f, y = -30f, x = -w / 2f;
        d.DrawRect(new Rect2(x - 1, y - 1, w + 2, 4), new Color(0.04f, 0.03f, 0.06f, 0.85f));
        d.DrawRect(new Rect2(x, y, w, 2), new Color(0.15f, 0.15f, 0.24f, 1f));
        Color c = Kind == "ally" ? new Color("#e8d070") : new Color("#e06a3a");
        d.DrawRect(new Rect2(x, y, w * frac, 2), c);
    }
}
