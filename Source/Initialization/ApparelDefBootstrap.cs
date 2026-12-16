using Lilly.ApparelStatCloner.Generation;
using Verse;

namespace Lilly.ApparelStatCloner.Initialization
{
    [StaticConstructorOnStartup]
    public static class ApparelDefBootstrap
    {
        static ApparelDefBootstrap()
        {
            LongEventHandler.ExecuteWhenFinished(() =>
            {
                LillyApparelStatClonerMod mod = LillyApparelStatClonerMod.Instance;
                if (mod == null) return;

                mod.Settings.EnsureDefaults();
                ApparelDefGenerator.Generate(mod.Settings, mod.Content);
            });
        }
    }
}
