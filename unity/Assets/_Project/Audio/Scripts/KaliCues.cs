namespace KaliRiverSweeper.Audio
{
    /// <summary>Paper foley cues for UI. The order matches KaliAudioDirector.cueClips.</summary>
    public enum KaliCue { PaperOpen, PaperClose, PageFlip, Tick, CardFlip, Stamp, Refuse, Slide }

    public static class KaliCues
    {
        /// <summary>No-op without a director (edit mode, bare test scenes). Works while Time.timeScale is 0.</summary>
        public static void Play(KaliCue cue)
        {
            KaliAudioDirector director = KaliAudioDirector.Instance;
            if (director != null) director.PlayCue(cue);
        }
    }
}
