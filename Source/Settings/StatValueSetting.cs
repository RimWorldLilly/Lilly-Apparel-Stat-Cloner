using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    public sealed class StatValueSetting : IExposable
    {
        public string StatDefName;
        public bool Enabled;
        public float Value;

        public StatValueSetting()
        {
        }

        public StatValueSetting(string statDefName, float value)
        {
            StatDefName = statDefName;
            Value = value;
            Enabled = false;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref StatDefName, "statDefName");
            Scribe_Values.Look(ref Enabled, "enabled", false);
            Scribe_Values.Look(ref Value, "value", 0f);
        }
    }
}
