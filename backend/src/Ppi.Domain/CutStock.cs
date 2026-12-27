namespace Ppi.Domain;

/// <summary>Pieces to cut from what was bought, such as 6 pins from a strip of 40.</summary>
public readonly record struct Cut(int UnitsEach, long Count);

/// <summary>
/// What there is of a part: whole ones as they were bought, and what is left of the one that was started.
/// A part that isn't itemized only has whole ones.
/// </summary>
/// <param name="Packs">How many whole ones. Below 0 if that many have to be bought first.</param>
/// <param name="Open">How many units are left of the one that was started.</param>
public readonly record struct CutStock(int PackSize, long Packs, long Open)
{
    public static CutStock Of(int packSize, long units) =>
        new(packSize, units / packSize, units % packSize);

    public long Units => Packs * PackSize + Open;

    /// <summary>How many have to be bought. 0 if there is enough.</summary>
    public long Missing => Math.Max(0, -Packs);

    /// <summary>
    /// Cuts pieces, the longest first, and starts a new strip only when no rest is long enough. Pieces can't
    /// be joined, so of the rests only the longest is kept. The others are thrown away.
    /// </summary>
    public CutStock Take(IEnumerable<Cut> cuts)
    {
        var (packSize, packs, open) = this;
        List<Cut> rests = [new((int)open, 1)];
        var bySize = cuts.GroupBy(c => Math.Min(c.UnitsEach, packSize), c => c.Count)
            .OrderByDescending(same => same.Key);
        foreach (var same in bySize)
        {
            var each = same.Key;
            var count = same.Sum();
            foreach (
                var rest in rests.Where(r => r.UnitsEach >= each).OrderBy(r => r.UnitsEach).ToList()
            )
            {
                count = CutFrom(rest, each, count, rests);
            }

            var perPack = packSize / each;
            if (count > 0)
            {
                var opened = (count + perPack - 1) / perPack;
                packs -= opened;
                CutFrom(new(packSize, opened), each, count, rests);
            }

            rests.RemoveAll(r => r.Count == 0);
        }

        return new(packSize, packs, rests.Select(r => r.UnitsEach).DefaultIfEmpty().Max());
    }

    /// <summary>How many times the pieces can be cut from what there is.</summary>
    public long TimesFor(IReadOnlyCollection<Cut> cuts)
    {
        var units = cuts.Sum(c => c.UnitsEach * c.Count);
        if (units == 0 || Packs < 0)
        {
            return 0;
        }

        // Without anything to throw away, the most that is possible is right, so try that first.
        long enough = 0;
        var most = Units / units;
        var next = most;
        while (enough < most)
        {
            if (Take(cuts.Select(c => c with { Count = c.Count * next })).Missing == 0)
            {
                enough = next;
            }
            else
            {
                most = next - 1;
            }

            next = enough + (most - enough + 1) / 2;
        }

        return enough;
    }

    /// <summary>Cuts from strips of the same length, one after another, and returns how many pieces are still needed.</summary>
    private static long CutFrom(Cut strips, int each, long count, List<Cut> rests)
    {
        long perStrip = strips.UnitsEach / each;
        var cut = Math.Min(count, perStrip * strips.Count);
        var finished = cut / perStrip;
        var (last, started) = (cut % perStrip, cut % perStrip > 0 ? 1 : 0);
        rests.Remove(strips);
        rests.Add(new(strips.UnitsEach - (int)perStrip * each, finished));
        rests.Add(new(strips.UnitsEach - (int)last * each, started));
        rests.Add(strips with { Count = strips.Count - finished - started });
        return count - cut;
    }
}
