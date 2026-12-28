using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using NeedleInAHaystack;
using NeedleInAHaystack.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class RecoveryGiftLeaderboard
{
    internal readonly struct Entry
    {
        internal readonly string Name;
        internal readonly long Pieces;
        internal readonly Texture Avatar;

        internal Entry(string name, long pieces, Texture avatar)
        {
            Name = name;
            Pieces = pieces;
            Avatar = avatar;
        }
    }

    internal sealed class Result
    {
        internal Entry[] Added = Array.Empty<Entry>();
        internal Entry[] Removed = Array.Empty<Entry>();
    }

    internal sealed class Round
    {
        private sealed class Viewer
        {
            internal string Id, Name, Avatar;
            internal long Added;
            internal long Removed;
        }

        private Dictionary<string, Viewer> viewers = new Dictionary<string, Viewer>(StringComparer.Ordinal);
        private RecoveryViewerGifts portraits;
        private float nextSample;
        private readonly List<Func<bool, bool>> pendingMeasurements = new List<Func<bool, bool>>();
        private readonly Viewer[] addedLeaders = new Viewer[3], removedLeaders = new Viewer[3];
        private Result frozen;

        internal void Record(RecoveryViewerGifts.Sender sender, RecoveryViewerGifts source, bool addition, long change)
        {
            if (frozen != null || change <= 0 || string.IsNullOrEmpty(sender.Id)) return;
            if (!viewers.TryGetValue(sender.Id, out var viewer))
            {
                viewer = new Viewer { Id = sender.Id };
                viewers.Add(sender.Id, viewer);
            }
            // Never retain a sender's native job, models or effect callbacks in the standings.
            viewer.Name = sender.Name;
            viewer.Avatar = sender.Avatar;
            if (source) portraits = source;
            if (addition) viewer.Added += change;
            else viewer.Removed += change;
            Promote(addition ? addedLeaders : removedLeaders, viewer, addition);
        }

        internal bool TrackMeasurement(Func<bool, bool> sample)
        {
            if (frozen != null) return false;
            pendingMeasurements.Add(sample);
            return true;
        }

        internal void Sample()
        {
            if (frozen != null || pendingMeasurements.Count == 0 || Time.time < nextSample) return;
            nextSample = Time.time + .2f;
            pendingMeasurements.RemoveAll(sample => sample(false));
        }

        internal Result Freeze()
        {
            if (frozen != null) return frozen;
            // Always read final progress, even when victory falls between samples.
            foreach (var sample in pendingMeasurements) sample(true);
            pendingMeasurements.Clear();
            frozen = new Result { Added = Top(addedLeaders, true), Removed = Top(removedLeaders, false) };
            Array.Clear(addedLeaders, 0, addedLeaders.Length);
            Array.Clear(removedLeaders, 0, removedLeaders.Length);
            viewers = null;
            portraits = null;
            return frozen;
        }

        // Scores only increase, so only the credited viewer can move up.
        private static void Promote(Viewer[] best, Viewer viewer, bool addition)
        {
            long value = addition ? viewer.Added : viewer.Removed;
            int i = 0;
            while (i < best.Length && best[i] != null)
            {
                if (best[i] == viewer) return;
                long other = addition ? best[i].Added : best[i].Removed;
                if (value > other || (value == other && string.CompareOrdinal(viewer.Id, best[i].Id) < 0)) break;
                i++;
            }
            if (i == best.Length) return;
            int end = i;
            while (end < best.Length - 1 && best[end] != null && best[end] != viewer) end++;
            for (int j = end; j > i; j--) best[j] = best[j - 1];
            best[i] = viewer;
        }

        private Entry[] Top(Viewer[] best, bool addition)
        {
            int count = 0;
            while (count < best.Length && best[count] != null) count++;
            var entries = new Entry[count];
            for (int i = 0; i < count; i++)
            {
                var v = best[i];
                entries[i] = new Entry(v.Name, addition ? v.Added : v.Removed, portraits ? portraits.PortraitForUrl(v.Avatar) : null);
            }
            return entries;
        }
    }

    private static readonly ConditionalWeakTable<HaystackDirector, Round> rounds = new ConditionalWeakTable<HaystackDirector, Round>();

    internal static Round For(HaystackDirector pile) => rounds.GetValue(pile, _ => new Round());

    internal static void BeginRound(HaystackDirector pile) => rounds.Remove(pile);

    internal static Result Snapshot(HaystackDirector pile) => For(pile).Freeze();

    internal static void Sample(HaystackDirector pile)
    {
        if (pile && rounds.TryGetValue(pile, out var round) && !pile.IsVictory) round.Sample();
    }

    internal static void BuildResultUi(HaystackDirector pile, Transform parent, TMP_Text style)
    {
        var result = Snapshot(pile);
        bool narrow = Screen.width / (float)Math.Max(1, Screen.height) < 1.35f;
        BuildBoard(parent, style, result.Added, GameLocalization.Text("Most hay added"),
            GameLocalization.Text("No hay added this round"),
            "+", new Color32(83, 132, 91, 255), narrow ? new Rect(.04f,.24f,.44f,.23f) : new Rect(.04f,.30f,.22f,.43f));
        BuildBoard(parent, style, result.Removed, GameLocalization.Text("Most hay cleared"),
            GameLocalization.Text("No hay cleared this round"),
            "−", new Color32(160, 79, 56, 255), narrow ? new Rect(.52f,.24f,.44f,.23f) : new Rect(.74f,.30f,.22f,.43f));
    }

    private static void BuildBoard(Transform parent, TMP_Text style, Entry[] entries, string title,
        string empty, string sign, Color accent, Rect bounds)
    {
        var board = Place(parent, title, bounds);
        board.gameObject.AddComponent<Image>().color = new Color32(24, 27, 26, 228);
        var stripe = Place(board, "Accent", new Rect(0, .79f, 1, .21f));
        stripe.gameObject.AddComponent<Image>().color = accent;
        AddLabel(stripe, style, GameLocalizationSupplement.ForDisplay(title, GameLocalization.CurrentCode), new Rect(.04f, .06f, .92f, .86f), Color.white, 24, TextAlignmentOptions.Center);
        if (entries.Length == 0)
        {
            AddLabel(board, style, GameLocalizationSupplement.ForDisplay(empty, GameLocalization.CurrentCode), new Rect(.05f, .14f, .9f, .53f), Color.white, 17, TextAlignmentOptions.Center);
            return;
        }
        for (int i = 0; i < entries.Length; i++)
        {
            var row = Place(board, "Rank " + (i + 1), new Rect(.035f, .53f - i * .235f, .93f, .21f));
            if (i == 0) row.gameObject.AddComponent<Image>().color = new Color32(94, 75, 40, 230);
            var tone = i == 0 ? new Color32(255, 219, 133, 255) : new Color32(245, 236, 220, 255);
            AddLabel(row, style, (i + 1).ToString(), new Rect(.01f,.12f,.12f,.74f), tone, 20, TextAlignmentOptions.Center);
            if (entries[i].Avatar)
            {
                var icon = Place(row, "Avatar", new Rect(.15f, .16f, .16f, .68f));
                var image = icon.gameObject.AddComponent<RawImage>();
                image.texture = entries[i].Avatar;
                image.raycastTarget = false;
            }
            else
            {
                string initial = string.IsNullOrEmpty(entries[i].Name) ? "?" : StringInfo.GetNextTextElement(entries[i].Name);
                AddLabel(row, style, initial, new Rect(.15f,.16f,.16f,.68f), tone, 18, TextAlignmentOptions.Center);
            }
            AddLabel(row, style, entries[i].Name, new Rect(.34f,.49f,.63f,.48f), tone, 17, TextAlignmentOptions.MidlineLeft);
            AddLabel(row, style, sign + entries[i].Pieces.ToString("N0", GameLocalization.Culture),
                new Rect(.34f,.04f,.63f,.43f), Color.white, 18, TextAlignmentOptions.MidlineLeft);
        }
    }

#if NEEDLE_GIFT_PANEL
    internal static bool CheckAppliedGrass(HaystackDirector pile, ulong owner, out string summary)
    {
        BeginRound(pile);
        RecoveryViewerGifts.Sender Viewer(string id, string name, bool live = true)
        {
            var sender = new RecoveryViewerGifts.Sender { Id = id, Name = name, CountsForLeaderboard = live };
            sender.BindLeaderboard(pile, null);
            return sender;
        }

        var alpha = Viewer("a", "Alpha");
        var beta = Viewer("b", "Beta");
        var gamma = Viewer("c", "Gamma");
        var repeat = Viewer("a", "Alpha");
        var preview = Viewer("preview", "Local preview", false);
        var random = new System.Random(45);
        var center = pile.DomeCenterWorld;
        center.y = pile.ClearingSurface(center);
        long starting = pile.RemainingPileHay;
        alpha.Added = pile.GrowHayRainPileServer(40, random);
        long firstBatch = alpha.Added;
        alpha.Added = firstBatch; // Re-reading one action total must not register another contribution.
        beta.Added = pile.GrowHayRainPileServer(20, random);
        gamma.Added = pile.GrowHayRainPileServer(10, random);
        repeat.Added = pile.GrowHayRainPileServer(30, random);
        preview.Added = 5000;
        long netAdded = pile.RemainingPileHay - starting;

        long cutBefore = pile.RemainingPileHay;
        alpha.Removed = pile.RemoveGiftAirstrikeHayServer(center, owner);
        beta.Removed = pile.RemoveGiftAirstrikeHayServer(center, owner);
        gamma.Removed = pile.RemoveGiftAirstrikeHayServer(center, owner);
        long netRemoved = cutBefore - pile.RemainingPileHay;
        var result = Snapshot(pile);
        long rankedAdded = result.Added.Sum(entry => entry.Pieces);
        long rankedRemoved = result.Removed.Sum(entry => entry.Pieces);
        alpha.Removed += 10000;
        bool pass = result.Added.Length == 3 && result.Removed.Length == 3 &&
            result.Added[0].Name == "Alpha" && result.Added[0].Pieces == alpha.Added + repeat.Added &&
            rankedAdded == netAdded && rankedRemoved == netRemoved && Snapshot(pile).Removed.Sum(entry => entry.Pieces) == netRemoved;
        summary = $"pass={pass} added={rankedAdded}/{netAdded} removed={rankedRemoved}/{netRemoved}";
        return pass;
    }
#endif

    private static RectTransform Place(Transform parent, string name, Rect rect)
    {
        var node = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        node.SetParent(parent, false);
        node.anchorMin = rect.min;
        node.anchorMax = rect.max;
        node.offsetMin = node.offsetMax = Vector2.zero;
        return node;
    }

    private static void AddLabel(Transform parent, TMP_Text style, string value, Rect rect, Color color,
        int size, TextAlignmentOptions alignment)
    {
        var node = Place(parent, "Label", rect);
        var label = node.gameObject.AddComponent<TextMeshProUGUI>();
        if (style)
        {
            label.font = style.font;
            label.fontSharedMaterial = style.fontSharedMaterial;
        }
        label.color = color;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = size;
        label.alignment = alignment;
        label.richText = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        label.text = value;
    }
}
