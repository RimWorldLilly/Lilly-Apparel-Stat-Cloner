using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using Verse;

namespace Lilly.ApparelStatCloner.Generation
{
    public static class ApparelTradeTagUtility
    {
        private static readonly string[] BaseTradeTags = { "BasicClothing", "Clothing", "Armor" };

        public static List<string> DiscoverAllTradeTags()
        {
            var tags = new HashSet<string>(BaseTradeTags, StringComparer.Ordinal);

            foreach (TraderKindDef trader in DefDatabase<TraderKindDef>.AllDefsListForReading)
            {
                if (trader?.stockGenerators == null) continue;
                foreach (StockGenerator generator in trader.stockGenerators)
                {
                    if (generator == null) continue;
                    Type type = generator.GetType();

                    foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        object value;
                        try { value = field.GetValue(generator); }
                        catch { continue; }

                        string memberName = field.Name;
                        if (field.FieldType == typeof(string))
                        {
                            bool isTradeTagField = memberName.IndexOf("tradeTag", StringComparison.OrdinalIgnoreCase) >= 0;
                            bool isTagGeneratorField = string.Equals(memberName, "tag", StringComparison.OrdinalIgnoreCase)
                                && type.Name.IndexOf("Tag", StringComparison.OrdinalIgnoreCase) >= 0;
                            if ((isTradeTagField || isTagGeneratorField) && value is string text && !string.IsNullOrWhiteSpace(text))
                                tags.Add(text.Trim());
                        }
                        else if (memberName.IndexOf("tradeTag", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            AddStringCollection(value, tags);
                        }
                    }

                    foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
                    {
                        if (property.GetIndexParameters().Length != 0 || property.Name.IndexOf("tradeTag", StringComparison.OrdinalIgnoreCase) < 0)
                            continue;
                        try { AddStringCollection(property.GetValue(generator), tags); }
                        catch { }
                    }
                }
            }

            return tags.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static void AddStringCollection(object value, HashSet<string> tags)
        {
            if (value is IEnumerable<string> strings)
            {
                foreach (string item in strings)
                    if (!string.IsNullOrWhiteSpace(item)) tags.Add(item.Trim());
            }
        }
    }
}
