namespace GARA.Input
{
    // Dev-only: lets a minigame player feed its own input (see the
    // Character Test window). Off is normal play; NoInput skips the
    // minigame, unseen, and counts every input as perfect.
    public enum AutoPlayMode
    {
        Off,
        Perfect,
        RandomFail,
        NoInput
    }
}
