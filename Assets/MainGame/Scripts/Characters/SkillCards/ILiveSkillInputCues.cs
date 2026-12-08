using System;

namespace GARA.Characters
{
    // A live session that also cues animation-only clips while its input
    // runs (e.g. a cooking clip each time an input set is cleared). The
    // clip plays on the performer and carries no effects.
    public interface ILiveSkillInputCues : ILiveSkillInputSession
    {
        event Action<string> ClipCued;
    }
}
