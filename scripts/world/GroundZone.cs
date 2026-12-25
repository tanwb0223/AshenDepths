using Godot;

namespace AshenDepths;

/// <summary>
/// Persistent ground area (poison cloud, burning ground, blizzard zone...).
/// Supports an optional delayed initial burst (Meteor) followed by lingering ticks.
/// </summary>
public partial class GroundZone : Node2D
{
    public Level Level;
    public Player Caster;
    public float Radius = 48f;
    public float Duration = 4f;
    public float TickInterval = 0.5f;
    public float Damage;       // damage per tick
    public float BurstDamage;  // optional initial burst damage
    public float Penetration;
    public bool Burst;
    public float Delay;
    public DamageType Type = DamageType.Fire;

    private float _life;
    private float _delayLeft;
    private float _tickTimer;
    private bool _burstDone;
    private float _pulse;
    private float _particleTimer;
    private DrawNode _vis;

    public override void _Ready()
    {
        ZIndex = 2;
        _delayLeft = Burst && Delay > 0f ? Delay : 0f;
        _life = _delayLeft + Mathf.Max(0.1f, Duration);
        _tickTimer = 0f;
        _vis = new DrawNode { OnDraw = DrawZone };
        AddChild(_vis);
        // opening elemental puff (e.g. poison cloud / burning ground)
        if (!Burst && Level != null) Level.SpawnNovaFx(Type, Position, Mathf.Max(22f, Radius * 0.85f));
        if (Burst && _delayLeft <= 0f) DoBurst();
    }

    private void DoBurst()
    {
        if (_burstDone) return;
        _burstDone = true;
        if (BurstDamage <= 0f) return;
        foreach (var e in Level.EnemiesInRadius(Position, Radius))
        {
            if (!IsInstanceValid(e) || e.Dead) continue;
            Caster?.ApplyPlayerDamage(e, new DamageInfo
            {
                Amount = BurstDamage, Type = Type, IsSkill = true, UsesAr = false, Penetration = Penetration,
            }, true);
        }
        Level.SpawnNovaFx(Type, Position, Mathf.Max(30f, Radius));
        AudioManager.I?.PlaySfx("explosion", -6f, 0.08f);
        Level.Shake(2.2f, 0.18f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _life -= dt;
        if (_life <= 0f)
        {
            QueueFree();
            return;
        }
        if (Burst && !_burstDone)
        {
            _delayLeft -= dt;
            _pulse += dt;
            _vis?.QueueRedraw();
            if (_delayLeft <= 0f)
            {
                DoBurst();
                _tickTimer = 0f;
            }
            return;
        }

        _pulse += dt;
        _particleTimer -= dt;
        if (_particleTimer <= 0f)
        {
            _particleTimer = 0.18f;
            Level.SpawnParticles(Position + new Vector2(Level.Rng.Range(-Radius * 0.5f, Radius * 0.5f), Level.Rng.Range(-Radius * 0.3f, Radius * 0.3f)),
                1, Combat.TypeColor(Type), 4f, 24f, 0.7f, 2f, -30f);
        }

        _tickTimer -= dt;
        if (_tickTimer <= 0f)
        {
            _tickTimer = Mathf.Max(0.15f, TickInterval);
            foreach (var e in Level.EnemiesInRadius(Position, Radius))
            {
                if (!IsValidTarget(e)) continue;
                Caster?.ApplyPlayerDamage(e, new DamageInfo
                {
                    Amount = Damage, Type = Type, IsSkill = true, UsesAr = false, Penetration = Penetration,
                }, true);
            }
        }
        _vis?.QueueRedraw();
    }

    private bool IsValidTarget(Enemy e) => e != null && IsInstanceValid(e) && !e.Dead;

    private void DrawZone(DrawNode d)
    {
        Color col = Combat.TypeColor(Type);
        float pulse = 0.5f + 0.5f * Mathf.Sin(_pulse * 6f);
        if (Burst && !_burstDone)
        {
            // telegraph ring before meteor lands
            float k = Mathf.Clamp(1f - _delayLeft / Mathf.Max(0.05f, Delay), 0f, 1f);
            d.DrawArc(Vector2.Zero, Radius * k, 0, Mathf.Tau, 28, new Color(col.R, col.G, col.B, 0.8f), 2f, true);
            d.DrawArc(Vector2.Zero, Radius, 0, Mathf.Tau, 28, new Color(col.R, col.G, col.B, 0.35f), 1f, true);
            return;
        }
        float alpha = 0.14f + 0.06f * pulse;
        d.DrawCircle(Vector2.Zero, Radius, new Color(col.R, col.G, col.B, alpha));
        d.DrawArc(Vector2.Zero, Radius, 0, Mathf.Tau, 32, new Color(col.R, col.G, col.B, 0.55f), 1.5f, true);
        for (int i = 0; i < 6; i++)
        {
            float a = _pulse * 1.3f + i * 1.047f;
            Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (Radius * 0.55f);
            d.DrawRect(new Rect2(p.Round(), new Vector2(2, 2)), new Color(col.R, col.G, col.B, 0.65f));
        }
    }
}
