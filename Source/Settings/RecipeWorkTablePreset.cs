using System.Collections.Generic;
using Verse;

namespace Lilly.ApparelStatCloner.Settings
{
    /// <summary>
    /// Recipe worktable mode and selected worktables saved independently.
    /// </summary>
    public sealed class RecipeWorkTablePreset : IExposable
    {
        public string Name;
        public RecipeUserEditMode Mode = RecipeUserEditMode.KeepOriginal;
        public List<string> WorkTableDefNames = new List<string>();

        public void ExposeData()
        {
            Scribe_Values.Look(ref Name, "name");
            Scribe_Values.Look(ref Mode, "mode", RecipeUserEditMode.KeepOriginal);
            Scribe_Collections.Look(ref WorkTableDefNames, "workTableDefNames", LookMode.Value);
            WorkTableDefNames ??= new List<string>();
        }
    }
}
