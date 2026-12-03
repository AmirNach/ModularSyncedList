using System;

namespace NetCom
{
    public enum NetMessageID : uint
    {
        // Tests.
        TestAuthentication = 0,
        TestGameState,
        TestOptions,

        //Audio
        PlayAudio = 20,

    }
}