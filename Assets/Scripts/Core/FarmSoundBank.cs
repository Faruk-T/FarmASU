using UnityEngine;

namespace FarmASU.Core
{
    /// <summary>
    /// References the farm recordings under Assets/Soung so they stay in the build.
    /// </summary>
    public class FarmSoundBank : ScriptableObject
    {
        public AudioClip birdsong;
        public AudioClip cowMoo;
        public AudioClip cowBell;
        public AudioClip chickenCluck;
        public AudioClip roosterCrow;
        public AudioClip menuMusic;
        public AudioClip[] farmMusic;

        public static FarmSoundBank Load()
        {
            return Resources.Load<FarmSoundBank>("Audio/FarmSoundBank");
        }
    }
}
