using UnityEngine;

namespace YouHaveToLeaf.Gameplay.Leaves
{
    /// <summary>
    /// Stores and reads the player's in-game selection of insects enabled for a run.
    /// </summary>
    public static class RunInsectSelection
    {
        private const string KeyPrefix = "RunInsect_";

        public static readonly (InsectType Type, string Label)[] AllInsects =
        {
            (InsectType.Ladybug, "Coccinelle"),
            (InsectType.Bee, "Abeille"),
            (InsectType.Scarab, "Scarabée"),
            (InsectType.Papillon, "Papillon"),
            (InsectType.Cafard, "Cafard"),
            (InsectType.Chenille, "Chenille"),
            (InsectType.Sauterelle, "Sauterelle")
        };

        public static bool IsEnabled(InsectType type, bool defaultValue = true)
        {
            if (type == InsectType.None)
            {
                return false;
            }

            return PlayerPrefs.GetInt(KeyPrefix + type, defaultValue ? 1 : 0) == 1;
        }

        public static void SetEnabled(InsectType type, bool enabled)
        {
            if (type == InsectType.None)
            {
                return;
            }

            PlayerPrefs.SetInt(KeyPrefix + type, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void SetAll(bool enabled)
        {
            for (int i = 0; i < AllInsects.Length; i++)
            {
                PlayerPrefs.SetInt(KeyPrefix + AllInsects[i].Type, enabled ? 1 : 0);
            }

            PlayerPrefs.Save();
        }
    }
}
