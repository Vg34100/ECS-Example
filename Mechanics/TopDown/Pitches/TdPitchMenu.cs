using System.Collections.Generic;
using ECS_Base.Mechanics.Core;
using ECS_Base.Mechanics.TopDown.Data;
using ECS_Base.Mechanics.TopDown.Systems;

namespace ECS_Base.Mechanics.TopDown.Pitches
{
    /// <summary>The title screen's PITCHES picker (DevMode): start any pitch, or jump straight to its showcase card.</summary>
    public static class TdPitchMenu
    {
        public readonly struct Entry
        {
            public readonly string Label, Sub;
            public readonly TdPitch Pitch;
            public readonly string Stage;
            public Entry(string label, string sub, TdPitch pitch, string stage) { Label = label; Sub = sub; Pitch = pitch; Stage = stage; }
        }

        public static readonly IReadOnlyList<Entry> Entries = new[]
        {
            new Entry(TdPitchInfo.Name(TdPitch.Lamplighter), TdPitchInfo.Blurb(TdPitch.Lamplighter), TdPitch.Lamplighter, ""),
            new Entry(TdPitchInfo.Name(TdPitch.Changeling), TdPitchInfo.Blurb(TdPitch.Changeling), TdPitch.Changeling, ""),
            new Entry(TdPitchInfo.Name(TdPitch.WalkingTown), TdPitchInfo.Blurb(TdPitch.WalkingTown), TdPitch.WalkingTown, ""),
            new Entry("CHANGELING: THE THREE DESIGNS", "The lineup only: left and right to look.", TdPitch.Changeling, "lineup"),
            new Entry("WALKING TOWN: THE SCENE", "The beast crossing the vale, on a loop.", TdPitch.WalkingTown, "scene"),
            new Entry("BACK", "", TdPitch.None, ""),
        };

        public static void Update(World world, TdSession session, TdInput input)
        {
            int count = Entries.Count;
            if (input.Up) { session.SubIndex = (session.SubIndex + count - 1) % count; TdSounds.Play(TdSounds.Menu); }
            if (input.Down) { session.SubIndex = (session.SubIndex + 1) % count; TdSounds.Play(TdSounds.Menu); }
            if (input.Back) { session.Pitch.Picker = false; return; }
            if (!input.Confirm) return;
            TdSounds.Play(TdSounds.Confirm);
            var e = Entries[System.Math.Clamp(session.SubIndex, 0, count - 1)];
            session.Pitch.Picker = false;
            if (e.Pitch == TdPitch.None) return;
            TdPitchRules.Start(world, session, e.Pitch, e.Stage);
        }
    }
}
