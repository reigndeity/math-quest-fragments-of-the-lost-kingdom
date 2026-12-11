namespace MathQuest.Audio
{
    /// <summary>Every sound effect in the game. Each one gets its clip and volume on Resources/Config/AudioLibrary.</summary>
    public enum Sfx
    {
        UiClick,
        KeyPress,
        TimeTick,
        OptionSelect,
        LevelSelect,
        Locked,
        QuestionPop,
        TilePick,
        TileDrop,
        Correct,
        Wrong,
        PlayerAttack,
        EnemyAttack,
        Hit,
        HeartBreak,
        StarPop1,
        StarPop2,
        StarPop3,
        NewBest,
        Whoosh,
        GuideAppear,
        Victory,
        Defeat,
        MapStar, // new sounds go at the end, so the library's entries keep their meaning
        TitlePop,
        FloaterSparkle,
        PlaySlide,
        MusicRiser, // no longer used (music changes blend instead); kept so the entries after it keep their numbers
        SlideIn,
        SlideOut,
        BannerLand
    }
}
