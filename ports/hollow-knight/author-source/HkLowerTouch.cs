// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;

// Pure decoder for the sole managed consumer of silk_panel_poll.
// Callbacks use lower-panel top-left normalized coordinates only; there is
// no Unity input, controller injection, or dependence on the render cadence.
internal sealed class HkLowerTouch
{
    const int Header = 4, Stride = 5, MaxContacts = 32;
    internal const int Capacity = Header + 256 * Stride;
    const float TapSlop = 11f, SwipeSlop = 14f;

    readonly HashSet<int> contacts = new HashSet<int>();
    bool havePanel, blocked, panning, moved;
    double generation;
    int width, height, primary = -1;
    float startX, startY, lastSwipeY;

    internal bool Visible { get { return havePanel; } }

    internal void Reset()
    {
        havePanel = false;
        ClearContacts();
    }

    void ClearContacts()
    {
        contacts.Clear();
        primary = -1;
        blocked = panning = moved = false;
    }

    static bool Finite(double value)
    {
        return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    // Pass the result of one poll, once. A negative result is a missed poll
    // (native mutex contention), not an end/cancel signal.
    internal void Consume(double[] batch, int count, Action<float, float> tap, Action<float> swipe)
    {
        if (count < 0) return;
        if (batch == null || count < Header || count > batch.Length
            || count > Capacity || (count - Header) % Stride != 0
            || !Finite(batch[0]) || batch[1] < 1 || batch[1] > 2048
            || batch[2] < 1 || batch[2] > 2048
            || !Finite(batch[1]) || !Finite(batch[2]) || batch[3] != 1)
        {
            Reset();
            return;
        }

        int w = (int)batch[1], h = (int)batch[2];
        if (!havePanel || generation != batch[0] || width != w || height != h)
        {
            ClearContacts();
            havePanel = true;
            generation = batch[0];
            width = w;
            height = h;
        }

        for (int i = Header; i < count; i += Stride)
        {
            double id = batch[i], phase = batch[i + 1], x = batch[i + 2], y = batch[i + 3];
            if (!Finite(id) || id < 0 || id > int.MaxValue || id != Math.Truncate(id)
                || !Finite(x) || x < 0 || x > 1 || !Finite(y) || y < 0 || y > 1) continue;
            if (phase == 0) Begin((int)id, (float)x, (float)y);
            else if (phase == 1) Move((int)id, (float)x, (float)y, swipe);
            else if (phase == 3 || phase == 4) End((int)id, (float)x, (float)y, phase == 4, tap, swipe);
        }
    }

    void Begin(int id, float x, float y)
    {
        if (contacts.Contains(id)) return; // duplicate does not re-arm a tap
        if (contacts.Count >= MaxContacts)
        {
            blocked = true;
            primary = -1;
            return;
        }
        contacts.Add(id);
        if (contacts.Count != 1)
        {
            blocked = true;
            primary = -1;
            return;
        }
        if (blocked) return;
        primary = id;
        startX = x;
        startY = lastSwipeY = y;
        panning = moved = false;
    }

    void Move(int id, float x, float y, Action<float> swipe)
    {
        if (blocked || id != primary) return;
        float dx = (x - startX) * width, dy = (y - startY) * height;
        if (dx * dx + dy * dy > TapSlop * TapSlop) moved = true;
        if (!panning && Math.Abs(dy) >= SwipeSlop && Math.Abs(dy) >= Math.Abs(dx) * 1.2f)
            panning = true;
        if (!panning) return;
        float delta = y - lastSwipeY;
        if (Math.Abs(delta) * height < 1f) return;
        lastSwipeY = y;
        if (swipe != null) swipe(delta);
    }

    void End(int id, float x, float y, bool canceled, Action<float, float> tap, Action<float> swipe)
    {
        if (!contacts.Remove(id)) return; // stale or duplicate end
        bool single = !blocked && id == primary;
        if (single && !canceled) Move(id, x, y, swipe);
        bool selected = single && !canceled && !moved && !panning;
        if (contacts.Count == 0) ClearContacts();
        if (selected && tap != null) tap(x, y);
    }
}
