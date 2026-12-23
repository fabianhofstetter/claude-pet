namespace ClaudePet.Play;

/// <summary>Was man mit der hochgehobenen Krabbe macht: schütteln, auf und ab pumpen, im Kreis drehen, langsam wiegen.</summary>
public enum HandMove { None, Shake, Pump, Spin, Rock }

/// <summary>Erkennt Bewegungen an der Mausbahn der letzten Sekunden. Rechnet nur mit Zeit und DIP, darum ohne Fenster testbar.</summary>
public sealed class HandMoves
{
    private const double Swing = 40; // DIP: kürzere Richtungswechsel sind Zittern

    private readonly record struct Sample(double T, double X, double Y);
    private readonly List<Sample> _path = new();

    public void Clear() => _path.Clear();

    /// <summary>Nächster Punkt der Bahn. Nach einem Treffer beginnt sie neu: weitermachen löst dieselbe Bewegung noch einmal aus.</summary>
    public HandMove Add(double t, double x, double y)
    {
        if (_path.Count > 0 && t - _path[^1].T < 0.015) return HandMove.None; // eine Maus meldet bis zu 1000-mal je Sekunde
        _path.RemoveAll(p => t - p.T > 6);
        _path.Add(new Sample(t, x, y));
        var move = Recognize(t);
        if (move != HandMove.None) Clear();
        return move;
    }

    private HandMove Recognize(double t)
    {
        var quick = _path.FindAll(p => t - p.T <= 1.3);
        var (w, h) = Size(quick);
        if (w > 2 * h && Turns(quick, p => p.X).Count >= 5) return HandMove.Shake;
        if (h > 2 * w && Turns(quick, p => p.Y).Count >= 4) return HandMove.Pump;

        // Kreis: die umrundete Fläche wächst mit jeder Runde; beim Hin und Her hebt sie sich auf. Eine Runde füllt 0,79 des Rechtecks.
        var round = _path.FindAll(p => t - p.T <= 3);
        (w, h) = Size(round);
        if (Math.Min(w, h) > Math.Max(60, 0.5 * Math.Max(w, h)) && Math.Abs(Area(round)) > 2.2 * w * h) return HandMove.Spin;

        var turns = Turns(_path, p => p.X);
        if (turns.Count < 5) return HandMove.None;
        var last = turns.GetRange(turns.Count - 5, 5);
        (w, h) = Size(_path.FindAll(p => p.T >= last[0]));
        bool gentle = last.Zip(last.Skip(1), (a, b) => b - a).All(gap => gap is > 0.4 and < 2);
        return gentle && w > 2 * h ? HandMove.Rock : HandMove.None;
    }

    private static (double W, double H) Size(List<Sample> path) => path.Count == 0 ? (0, 0)
        : (path.Max(p => p.X) - path.Min(p => p.X), path.Max(p => p.Y) - path.Min(p => p.Y));

    private static double Area(List<Sample> path)
    {
        double sum = 0;
        for (int i = 1; i < path.Count; i++)
            sum += (path[i - 1].X - path[0].X) * (path[i].Y - path[0].Y) - (path[i].X - path[0].X) * (path[i - 1].Y - path[0].Y);
        return sum / 2;
    }

    /// <summary>Zeitpunkte, an denen die Bahn auf einer Achse um mehr als <see cref="Swing"/> umkehrt.</summary>
    private static List<double> Turns(List<Sample> path, Func<Sample, double> axis)
    {
        var turns = new List<double>();
        if (path.Count == 0) return turns;
        double lo = axis(path[0]), hi = lo, extreme = lo, at = path[0].T;
        int dir = 0;
        foreach (var p in path)
        {
            double v = axis(p);
            if (dir == 0)
            {
                (lo, hi) = (Math.Min(lo, v), Math.Max(hi, v));
                if (v - lo >= Swing) dir = 1;
                else if (hi - v >= Swing) dir = -1;
                (extreme, at) = (v, p.T);
            }
            else if ((v - extreme) * dir >= 0) (extreme, at) = (v, p.T);
            else if ((extreme - v) * dir >= Swing)
            {
                turns.Add(at);
                dir = -dir;
                (extreme, at) = (v, p.T);
            }
        }
        return turns;
    }
}
