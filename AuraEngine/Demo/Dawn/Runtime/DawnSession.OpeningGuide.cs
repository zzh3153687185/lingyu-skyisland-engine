using AuraEngine.Demo.Dawn.Runtime.State;
using AuraEngine.Demo.Dawn.Simulation;
using System.Globalization;
using System.Linq;
using System.Resources;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    internal sealed record OpeningGuide(string Instruction, string Detail, string Icon,
        vec2? Target = null, string Marker = "", bool BookInReach = false);

    private static readonly ResourceManager OpeningWords =
        new("AuraEngine.Demo.Dawn.Runtime.OpeningStrings", typeof(DawnSession).Assembly);

    private static string OpeningText(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentUICulture, OpeningWords.GetString(key, CultureInfo.CurrentUICulture) ?? key, args);

    internal static OpeningGuide? ResolveOpeningGuide(DawnPlaythroughState save, DawnSimulation simulation, DawnCatalog catalog, vec2 position)
    {
        if (simulation.State.CompletedQuests.Contains("dawn.quest.tools")) return null;
        if (!save.BookAcquired)
        {
            double distance = Distance(-18, -12, position);
            bool near = distance < 2;
            string marker = DawnText.Format("ExhibitBookDistance", "", distance).TrimStart();
            return new(OpeningText(near ? "TakeBook" : "ApproachBook"), marker, "dawn.book",
                new vec2(-18, -12), marker, near);
        }

        if (simulation.EventCount("discovered", "dawn.homestead") == 0)
        {
            string marker = DawnText.Format("ExhibitHomeDistance", "", Distance(0, 0, position)).TrimStart();
            return new(DawnText.Get("JourneyStep_discovered_dawn.homestead"), marker, "dawn.book",
                new vec2(0, 0), marker);
        }

        if (simulation.EventCount("crafted", "dawn.crude_tool") > 0) return null;
        var recipe = catalog.Recipes["dawn.recipe.crude_tool"];
        foreach (var (item, required) in recipe.Inputs)
        {
            long owned = simulation.Inventory.Count(item);
            if (owned >= required) continue;
            string name = catalog.Items[item].Name;
            string stock = DawnText.Format("MaterialStock", name, owned, required);
            var node = save.ResourceNodes.Values
                .Where(n => n.ItemId == item && n.Remaining > 0 && DawnMap.Area(n.X) == DawnMap.Area(position.X))
                .MinBy(n => Distance(n.X, n.Y, position));
            if (node is null) return new(OpeningText("FindResource", name), stock, item);

            double distance = Distance(node.X, node.Y, position);
            string marker = OpeningText("ResourceDistance", name, distance);
            return new(OpeningText(distance <= 2 ? "Gather" : "ApproachResource", name), stock, item,
                new vec2((float)node.X, (float)node.Y), marker);
        }
        return new(OpeningText("CraftTool"), OpeningText("MaterialsReady"), recipe.Output);
    }
}
