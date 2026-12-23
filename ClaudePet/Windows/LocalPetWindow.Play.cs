using System.Windows;
using ClaudePet.Play;
using ClaudePet.Sprites;

namespace ClaudePet.Windows;

/// <summary>
/// Unsinn, den man nur durch Bewegen der Krabbe entdeckt (Liste: <see cref="Secrets"/>), dazu Baby-Krabben und das Fangen-Spiel.
/// Alles hier ist Bewegung um der Bewegung willen: im Ruhig-Modus bleibt es aus.
/// </summary>
public sealed partial class LocalPetWindow
{
    private const double CrackSpeed = 1700;  // DIP pro Sekunde: Fall aus einem halben Bildschirm oder ein kräftiger Wurf
    private const double HealAfter = 20;     // Sekunden ohne Aufprall, dann sind die Risse weg
    private const int MaxBabies = 3;         // mehr passen nicht unter die Sprechblase, wenn alle auf dem Kopf sitzen

    private readonly HandMoves _hand = new();
    private readonly List<BabyPetWindow> _babies = new();
    private readonly Queue<string> _finds = new(); // neu entdeckte Geheimnisse, eins nach dem anderen
    private string? _say;                          // wird gesagt, sobald sie wieder steht: in der Luft läge die Blase oft außerhalb des Bildes
    private int _cracks;
    private double _lastCrack;
    private bool _byHand, _knockReady;             // nur was die Hand auslöst, macht Risse, kein Sturz aus eigenem Antrieb
    private double _dizzyUntil, _nextStar;
    private int _puff;
    private bool _lulled;
    private double _spin, _spinRate;               // Vierteldrehungen im Flug
    private int _wallHits, _airCatches, _corners, _hangDir = 1;
    private double _rainbowUntil, _nextColor;
    private int _caught, _tagShown;
    private double _mercyUntil;
    private bool _fleeing;

    private bool PlayOn => !Calm && _tour == Tour.Off && !Asking && !_updating && !_settings.Frozen;
    private bool Airborne => _state is State.Held or State.Falling or State.Float or State.Climb or State.Hang;
    private double Ceiling => Math.Max(0, Area.Height - CrabHeight);

    protected override double BubbleBottom => base.BubbleBottom - _babies.Where(b => b.Riding).Sum(b => b.BodyHeight);

    // ---------- Entdecken ----------

    private int FoundCount => Secrets.All.Count(s => _settings.Found.Contains(s.Key));

    /// <param name="again">Was sie sagt, wenn das Geheimnis schon bekannt ist; null = nichts.</param>
    private void Found(string key, string text, string? again = null)
    {
        if (_settings.Found.Contains(key)) { _say = again; return; }
        _settings.Found.Add(key);
        _settings.Save();
        _finds.Enqueue($"{text} Geheimnis {FoundCount} von {Secrets.All.Length}: „{Secrets.All.First(s => s.Key == key).Name}“!");
    }

    private void UpdatePlay(double now, double dt)
    {
        if (_cracks > 0 && now - _lastCrack > HealAfter) _cracks = 0;
        if (Calm) { _puff = 0; _dizzyUntil = 0; _rainbowUntil = Math.Min(_rainbowUntil, now); }

        if (IsVisible && !Airborne && _state != State.Tag)
        {
            if (_finds.Count > 0) { if (!BubbleBusy) ShowBubble(_finds.Dequeue(), 5); }
            else if (_say != null) { ShowBubble(_say, 2.5); _say = null; }
        }

        if (now < _dizzyUntil && now > _nextStar) { Burst(CrabSprites.Star, 1); _nextStar = now + 0.5; }

        if (_rainbowUntil > 0 && now > _nextColor)
        {
            _nextColor = now + 0.4; // gut zwei Farben je Sekunde: unter der Grenze, ab der Blinken Anfälle auslösen kann
            bool over = now >= _rainbowUntil;
            if (over) _rainbowUntil = 0;
            SetColor(over ? _settings.Color : PetColors.All[(int)(now / 0.4) % PetColors.All.Length].Key);
        }

        // Eine Frage muss man anklicken können: dafür bleibt sie stehen, und oben am Rand läge die Blase außerhalb des Bildes.
        if (_state == State.Tag && Asking) EndTag();
        if (BubbleHoldsPet && _state is State.Float or State.Climb or State.Hang) { _puff = 0; LetGo(); }

        // Fragen brauchen den Platz über dem Kopf, und kopfüber oder beim Rennen hält sich niemand fest.
        if (BubbleHoldsPet || _spinRate != 0 || _state is State.Float or State.Climb or State.Hang or State.Tag) RidersOff();
        PlaceRiders();
        int place = 0;
        foreach (var b in _babies)
        {
            if (!b.Dragging && b.Monitor != Monitor) b.SetMonitor(Monitor); // wohnt da, wo die Mama wohnt
            b.Frame(now, dt, _x, CrabWidth, _lift, _state == State.Sleep, Calm, b.Riding ? 0 : place++);
        }
    }

    /// <summary>Die Anteile an der Pose, die über jedem Zustand liegen.</summary>
    private CrabPose WithPlay(CrabPose p, double now)
    {
        if (now < _dizzyUntil) p = p with { Eyes = Eyes.Dizzy };
        return p with { Cracks = _cracks, Puff = _puff };
    }

    // ---------- In der Hand ----------

    private void DragStarted(bool caughtInFlight)
    {
        _hand.Clear();
        _corners = _wallHits = 0;
        _spin = _spinRate = 0;
        _knockReady = _lulled = false;
        _byHand = true;
        _airCatches = caughtInFlight ? _airCatches + 1 : 0;
        if (_airCatches >= 2 && PlayOn) ShowBubble("Na gut, Fangen! Lass mich los.", 3);
    }

    private void Dragged(Point hand, double minX, double maxX)
    {
        PlaceRiders();
        if (!PlayOn) return;
        double now = Now;

        // Anklopfen wie ein Ei: erst weg von allen Rändern, dann mit Schwung dagegen.
        double toEdge = Math.Min(Math.Min(_x - minX, maxX - _x), Math.Min(_lift, Ceiling - _lift));
        if (toEdge > 40) _knockReady = true;
        else if (toEdge <= 0 && _knockReady)
        {
            _knockReady = false;
            Impact(1.2 * new Vector(_throwVx, _throwVy).Length);
        }

        const double Corner = 60;
        bool left = _x < minX + Corner, right = _x > maxX - Corner, bottom = _lift < Corner, top = _lift > Ceiling - Corner;
        if ((left || right) && (bottom || top)) _corners |= 1 << ((right ? 1 : 0) + (top ? 2 : 0));
        if (_corners == 15)
        {
            _corners = 0;
            _rainbowUntil = now + 20;
            Burst(CrabSprites.Star, 8);
            Found("ecken", "Regenbogenparty!", "Regenbogenparty!");
        }

        switch (_hand.Add(now, hand.X, hand.Y))
        {
            case HandMove.Shake:
                _lulled = false;
                _puff = 0;
                RidersOff();
                if (DateTime.Now.Month == 12) Burst(CrabSprites.Snow, 9); // im Dezember eine Schneekugel
                else foreach (var loot in new[] { CrabSprites.Coin, CrabSprites.Seashell, CrabSprites.Star }) Burst(loot, 2);
                Found("schuetteln", DateTime.Now.Month == 12 ? "Es schneit!" : "He, meine Taschen!", DateTime.Now.Month == 12 ? "Es schneit!" : "Alles wieder einsammeln …");
                break;
            case HandMove.Spin:
                _dizzyUntil = now + 7;
                _lulled = false;
                Found("drehwurm", "Mir ist sooo schwindelig …", "Alles dreht sich …");
                break;
            case HandMove.Pump when _puff == 3:
                PopBalloon();
                _dizzyUntil = now + 4;
                _say = "Das war zu viel Luft!";
                break;
            case HandMove.Pump:
                ClearFace();
                _puff++;
                break;
            case HandMove.Rock:
                _lulled = true;
                Found("wiegen", "Zzz … so schön …");
                break;
        }
    }

    /// <summary>Losgelassen, das Tempo steht schon in _vx und _vy. true, wenn daraus etwas anderes wird als ein Fall.</summary>
    private bool ReleasedIntoPlay(double minX, double maxX)
    {
        if (!PlayOn) return false;
        double speed = new Vector(_vx, _vy).Length;
        bool still = speed < 250 && !_lulled;
        if (_airCatches >= 2)
        {
            _airCatches = 0;
            Found("fangen", "Fangen geht auch über mein Menü.");
            StartTag();
            return true;
        }
        if (_puff > 0)
        {
            Enter(State.Float, Now + 2 + 2 * _puff);
            Found("ballon", "Ich konnte fliegen!");
        }
        else if (still && _lift >= Ceiling - 1)
        {
            Enter(State.Hang, Now + 9);
            Found("fledermaus", "Von oben sieht alles anders aus.");
        }
        else if (still && _lift > CrabHeight && (_x <= minX + 1 || _x >= maxX - 1))
        {
            Enter(State.Climb, double.MaxValue);
            Found("wand", "Klettern kann ich auch!");
        }
        else
        {
            if (speed > 1500) _spinRate = _vx < 0 ? -9 : 9;
            return false;
        }
        _vx = _vy = 0;
        ClearFace();
        return true;
    }

    /// <summary>Aufgepumpt oder quer reicht sie bis in ihre Sprechblase: eine beiläufige geht zu, eine wichtige bleibt.</summary>
    private void ClearFace()
    {
        if (!BubbleHoldsPet) HideBubble();
    }

    // ---------- Fliegen, klettern, hängen ----------

    private void LetGo()
    {
        _byHand = false;
        _vx = _vy = 0;
        Enter(State.Falling, double.MaxValue);
    }

    private void PopBalloon()
    {
        _puff = 0;
        Burst(CrabSprites.Star, 6);
        if (_state == State.Float) LetGo();
    }

    private void FloatFrame(double now, double dt)
    {
        _lift += (40 + 25 * _puff) * dt;
        _x += Math.Sin(now * 1.5) * 40 * dt;
        if (Calm || now > _stateUntil || _lift >= Ceiling) PopBalloon();
    }

    private void ClimbFrame(double now, double dt, double minX)
    {
        _lift += 90 * dt;
        if (Calm) { LetGo(); return; }
        if (_lift < Ceiling) return;
        _hangDir = _x <= minX + 1 ? 1 : -1; // oben angekommen: weiter an der Decke entlang
        Enter(State.Hang, now + 9);
    }

    private void HangFrame(double now, double dt, double minX, double maxX)
    {
        _lift = Ceiling;
        _x += _hangDir * WalkSpeed * dt;
        if (_x <= minX) _hangDir = 1;
        else if (_x >= maxX) _hangDir = -1;
        if (Calm || now > _stateUntil) LetGo();
    }

    // ---------- Aufprall, Risse, Nachwuchs ----------

    private void HitWall(double speed)
    {
        Impact(speed);
        _spinRate = -_spinRate;
        if (++_wallHits == 2 && _byHand) Found("flipper", "Pling, pling!", "Pling, pling!");
    }

    private void HitFloor(double speed)
    {
        if (Math.Abs(_spin) >= 4) Found("salto", "Salto! Hast du das gesehen?");
        _spin = _spinRate = 0;
        Impact(speed);
    }

    private void Impact(double speed)
    {
        if (speed < CrackSpeed || !_byHand || !PlayOn) return;
        RidersOff();
        _lulled = false;
        _lastCrack = Now;
        _cracks++;
        Burst(CrabSprites.Shard, 2 * _cracks);
        if (_cracks <= 3)
        {
            _say = _cracks switch { 1 => "Knack!", 2 => "Knack, knack …", _ => "Da bewegt sich was!" };
            return;
        }
        _cracks = 0;
        if (_babies.Count < MaxBabies) Hatch();
        else _say = "Das Nest ist voll!";
    }

    private void Hatch()
    {
        var colors = PetColors.All.Where(c => c.Key != _settings.Color).ToArray();
        var baby = new BabyPetWindow(colors[Rnd.Next(colors.Length)].Key, _settings.Scale, Monitor, _x + CrabWidth / 2, _lift + 1);
        baby.Released += TryRide;
        baby.SentHome += b => { b.Close(); _babies.Remove(b); };
        _babies.Add(baby);
        if (IsVisible) baby.Show();
        baby.ShowBubble("Mama!", 3);
        Found("baby", "Huch, ein Baby!", "Noch eins!");
    }

    private void SendBabiesHome()
    {
        foreach (var b in _babies) b.Close();
        _babies.Clear();
        ShowBubble("Schlaft gut, ihr Kleinen!", 3);
    }

    /// <summary>Oberkante des Kopfes samt allen, die schon darauf sitzen.</summary>
    private double HeadTop => _lift + (CrabHeight - TopRow * PxDip) * (1 + 0.13 * _puff);

    private void TryRide(BabyPetWindow baby)
    {
        if (Airborne || _state == State.Tag || BubbleHoldsPet || baby.Monitor != Monitor) return;
        double top = HeadTop + _babies.Where(b => b.Riding).Sum(b => b.BodyHeight);
        var c = baby.Center;
        if (Math.Abs(c.X - (_x + CrabWidth / 2)) > CrabWidth * 0.6 || c.Y < _lift + CrabHeight * 0.3 || c.Y > top + 1.5 * baby.CrabHeight) return;
        baby.Ride(c.X, top);
        // Wer oben sitzt, steht hinten in der Liste: so bleibt die Reihenfolge im Turm.
        _babies.Remove(baby);
        _babies.Add(baby);
        PlaceRiders();
        LayoutOverlays(); // die Blase rückt über den Turm
        Found("huckepack", "Alles einsteigen!");
        if (_babies.Count(b => b.Riding) == MaxBabies) Found("turm", "Nicht wackeln!", "Nicht wackeln!");
    }

    private void PlaceRiders()
    {
        double top = HeadTop;
        foreach (var b in _babies.Where(b => b.Riding))
        {
            b.Ride(_x + CrabWidth / 2, top);
            top += b.BodyHeight;
        }
    }

    private void RidersOff()
    {
        if (!_babies.Any(b => b.Riding)) return;
        foreach (var b in _babies.Where(b => b.Riding)) b.Hop();
        LayoutOverlays();
    }

    // ---------- Fangen ----------

    private void StartTag()
    {
        if (Calm || Asking || _updating || _settings.Frozen) return;
        if (!IsVisible) ToggleHidden();
        Interact();
        _caught = 0;
        _tagShown = -1;
        _puff = 0;
        _vx = _vy = 0;
        _dodging = _fleeing = false;
        ClearFace(); // sonst verdeckt eine alte Blase die Uhr
        Enter(State.Tag, Now + TagGame.Seconds);
    }

    private void TagFrame(double now, double dt, double minX, double maxX)
    {
        if (Calm || now > _stateUntil) { EndTag(); return; }
        if (_lift > 0 || _vy < 0)
        {
            _vy += Gravity * dt;
            _lift -= _vy * dt;
            _x += _vx * dt;
            if (_lift <= 0) _lift = _vx = _vy = 0;
        }
        else
        {
            var cursor = CursorLocal();
            _fleeing = (cursor - new Point(_x + CrabWidth / 2, Area.Bottom - CrabHeight / 2)).Length < TagGame.FearDistance;
            if (_fleeing)
            {
                var (dir, jump) = TagGame.Flee(_x, CrabWidth, cursor.X, minX, maxX);
                if (jump) Leap(dir);
                else
                {
                    _facing = dir;
                    _x += dir * TagGame.Speed(_caught) * dt;
                }
            }
        }
        int left = (int)Math.Ceiling(_stateUntil - now);
        if (left == _tagShown) return;
        _tagShown = left;
        // Leiseste Stufe: ein Screenreader soll nicht jede Sekunde ansagen, und eine Meldung geht vor.
        ShowBubble($"Fang mich! {_caught} gefangen, {left} s", 1.2, BubbleLevel.Ambient);
    }

    private void Leap(int dir)
    {
        _facing = dir;
        _vx = dir * 1.3 * TagGame.Speed(_caught);
        _vy = -1100;
    }

    private void Caught(double minX, double maxX)
    {
        if (Now < _mercyUntil) return; // ein Doppelklick zählt einmal
        _mercyUntil = Now + 0.5;
        _caught++;
        _tagShown = -1; // Zahl sofort zeigen
        Burst(CrabSprites.Star, 5);
        Leap(_x - minX > maxX - _x ? -1 : 1);
    }

    private void EndTag()
    {
        bool record = _caught > _settings.TagRecord;
        if (record)
        {
            _settings.TagRecord = _caught;
            _settings.Save();
        }
        Interact();
        if (_lift > 0) LetGo();
        else Enter(State.Idle, Now + 3);
        ShowBubble(_caught == 0 ? "Zeit um! Mich kriegst du nie."
            : record ? $"Zeit um! {_caught} Mal gefangen, neuer Rekord!"
            : $"Zeit um! {_caught} Mal gefangen. Dein Rekord: {_settings.TagRecord}.", 5);
    }

    private MenuEntry PlayMenu()
    {
        var entries = new List<MenuEntry>
        {
            _state == State.Tag ? MenuEntry.Item("_Fangen beenden", EndTag)
                : MenuEntry.Item(Calm ? "_Fangen (aus, solange ruhig)" : _settings.TagRecord > 0 ? $"_Fangen spielen (Rekord: {_settings.TagRecord})" : "_Fangen spielen", StartTag, enabled: !Calm && !Asking),
        };
        if (_babies.Count > 0) entries.Add(MenuEntry.Item(_babies.Count == 1 ? "_Baby ins Nest bringen" : "_Babys ins Nest bringen", SendBabiesHome));
        entries.Add(MenuEntry.Item($"_Geheimnisse ({FoundCount} von {Secrets.All.Length}) …", () => OpenHelp(secrets: true)));
        return MenuEntry.Group("Spiel und _Quatsch", entries.ToArray());
    }
}
