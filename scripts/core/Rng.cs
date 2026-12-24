using System;
using System.Collections.Generic;

namespace AshenDepths;

/// <summary>Small deterministic-friendly RNG helper.</summary>
public class Rng
{
    private readonly Random _r;

    public Rng() { _r = new Random(); }
    public Rng(int seed) { _r = new Random(seed); }

    public int Next(int maxExclusive) => _r.Next(maxExclusive);
    public int Range(int minInc, int maxInc) => maxInc <= minInc ? minInc : _r.Next(minInc, maxInc + 1);
    public float Value => (float)_r.NextDouble();
    public float Range(float min, float max) => min + (float)_r.NextDouble() * (max - min);
    public bool Chance(float p) => _r.NextDouble() < p;
    public T Pick<T>(IList<T> list) => list[_r.Next(list.Count)];
    public T Pick<T>(T[] arr) => arr[_r.Next(arr.Length)];

    public void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _r.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public int Weighted(IList<float> weights)
    {
        float total = 0;
        for (int i = 0; i < weights.Count; i++) total += Math.Max(0, weights[i]);
        if (total <= 0) return 0;
        float roll = (float)_r.NextDouble() * total;
        for (int i = 0; i < weights.Count; i++)
        {
            roll -= Math.Max(0, weights[i]);
            if (roll <= 0) return i;
        }
        return weights.Count - 1;
    }
}
