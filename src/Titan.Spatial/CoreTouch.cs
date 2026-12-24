using System.Numerics;

namespace Titan.Spatial;

public sealed partial class App
{
    const string CoreId = "energy";
    string CoreKey => _hud ? "hud:energy" : "energy";
    bool _movingCore, _coreHover;
    Vector2 _coreDelta;
    (int X, int Y, int Size) _hitCore;

    // The full-screen canvas stays click-through. Only the visible centre takes clicks.
    void TrackCore()
    {
        if (_unseen) return;
        if (_hidden || _eye.Booting || _exitAt > 0 || !_eye.Built)
        {
            if (_hitCore.Size != 0) { Untouch(CoreId); _hitCore = default; _coreHover = _movingCore = false; }
            return;
        }
        var half = (int)Math.Clamp(_eye.R.V * .79f, 22, 94);
        var x = (int)MathF.Round(_eye.X.V) - half;
        var y = (int)MathF.Round(_eye.Y.V) - half;
        var size = 2 * half;
        if (_hitCore == (x, y, size)) return;
        _hitCore = (x, y, size);
        Touch(CoreId, x, y, size, size);
    }

    Vector2 LimitCore(Vector2 pt, float radius)
    {
        float margin = Math.Min(Math.Min(_w, Bottom) * .4f, radius * 1.15f + 9);
        return new(Math.Clamp(pt.X, margin, _w - margin), Math.Clamp(pt.Y, margin, Bottom - margin));
    }

    void DragCore(Vector2 change)
    {
        if (!_movingCore) return;
        _coreDelta += change;
        if (!_coreDragged && _coreDelta.LengthSquared() < 16) return;
        _coreDragged = true;
        var pt = LimitCore(new Vector2(_eye.X.V, _eye.Y.V) + _coreDelta, _eye.R.V);
        _coreDelta = default;
        _eye.X.Jump(pt.X); _eye.Y.Jump(pt.Y);
        _hudSince = _now;
    }

    bool _coreDragged;
    void DropCore(bool click)
    {
        if (!_movingCore) return;
        _movingCore = false;
        if (_coreDragged)
        {
            _kept[CoreKey] = new(_eye.X.V, _eye.Y.V);
            _coreDragged = false;
            Save();
        }
        else if (click) Act(CoreId, "talk");
        Home();
    }

    void CenterCore()
    {
        _kept.Remove("energy"); _kept.Remove("hud:energy");
        Save(); Home();
    }
}
