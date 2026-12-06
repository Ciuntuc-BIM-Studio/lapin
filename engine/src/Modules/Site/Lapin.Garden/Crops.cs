using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// A crop as a bed grows, counts and draws it (docs/plan-garden.md §4): its names (English, Romanian, Latin), its botanical family
/// (for the rotation of a later stage), its group, its habit (how it is drawn), its size, its spacing in the row and between rows,
/// the days from sowing or planting to the first harvest, how much sun it needs, how much frost it takes and the soil's pH it likes.
/// Every value is indicative: the user edits them and adds crops of their own (<see cref="Crops.Project"/>).
/// </summary>
public sealed record Crop(
    string Key, string Name, string Ro, string? Latin, string Family, string Group, string Habit,
    double Height, double Spread, double InRow, double Between,
    int? Days, string From, string Sun, string Frost, double PhMin, double PhMax,
    string Color, string? Bloom = null)
{
    /// <summary>The realistic view's kind of plant it is drawn as (the garden's own generators, ui/src/modules/garden/plants.ts, or the app's grass for a sown grain).</summary>
    public string Kind => Habit switch
    {
        "maize" => "garden-maize",
        "flower" => "garden-flower",
        "grain" => "ground",
        _ => "garden-vegetable",
    };

    /// <summary>Plants per square metre at its spacing.</summary>
    public double PerSquareMetre => 1 / (InRow * Between);
}

/// <summary>
/// The crop library: the crops Lapin ships (<see cref="Builtin"/>, common in Romania, indicative) and the project's own
/// (<see cref="Class"/> resources, made or changed by the user: one with a shipped crop's key stands in its place).
/// </summary>
public static class Crops
{
    /// <summary>A crop of the project's own library: a resource whose attributes are the crop's fields.</summary>
    public const string Class = "LapinGardenCrop";

    public static readonly string[] Groups = ["vegetable", "herb", "flower", "field", "fruit"];
    public static readonly string[] Habits = ["vegetable", "maize", "flower", "grain"];
    public static readonly string[] Froms = ["sow", "transplant", "plant", "perennial"];
    public static readonly string[] Suns = ["full", "partial", "shade"];
    public static readonly string[] Frosts = ["tender", "half-hardy", "hardy"];

    /// <summary>Where the shipped values come from, said with them.</summary>
    public const string Source =
        "Lapin's own indicative table: typical values of European and Romanian vegetable growing and gardening practice, rounded. " +
        "Not taken from PFAF, Practical Plants, Growstuff, OpenFarm or Wikipedia. Check them for your place and variety and change them.";

    /// <summary>
    /// The crops Lapin ships, common in Romania: vegetables (maize and the field crops of a small farm among them), herbs, flowers and
    /// strawberries. Heights and spreads are a grown plant's; spacings those usual in a garden (a field crop's those of the field);
    /// days from sowing (sow), from planting out a seedling (transplant) or a bulb, set or tuber (plant), none for a perennial.
    /// </summary>
    public static readonly IReadOnlyList<Crop> Builtin =
    [
        // Nightshades (Solanaceae).
        new("tomato", "Tomato", "Roșie", "Solanum lycopersicum", "Solanaceae", "vegetable", "vegetable", 1.5, 0.6, 0.5, 0.8, 75, "transplant", "full", "tender", 6.0, 6.8, "#3f7d32"),
        new("cherry-tomato", "Cherry tomato", "Roșie cherry", "Solanum lycopersicum var. cerasiforme", "Solanaceae", "vegetable", "vegetable", 1.6, 0.6, 0.5, 0.8, 60, "transplant", "full", "tender", 6.0, 6.8, "#447f35"),
        new("pepper", "Sweet pepper", "Ardei gras", "Capsicum annuum", "Solanaceae", "vegetable", "vegetable", 0.6, 0.45, 0.35, 0.6, 70, "transplant", "full", "tender", 6.0, 6.8, "#3c7a30"),
        new("hot-pepper", "Hot pepper", "Ardei iute", "Capsicum annuum", "Solanaceae", "vegetable", "vegetable", 0.6, 0.4, 0.3, 0.6, 75, "transplant", "full", "tender", 6.0, 6.8, "#417c33"),
        new("eggplant", "Eggplant", "Vânătă", "Solanum melongena", "Solanaceae", "vegetable", "vegetable", 0.8, 0.6, 0.5, 0.75, 75, "transplant", "full", "tender", 5.5, 6.8, "#4a6e3a"),
        new("potato", "Potato", "Cartof", "Solanum tuberosum", "Solanaceae", "field", "vegetable", 0.6, 0.5, 0.3, 0.7, 100, "plant", "full", "half-hardy", 5.0, 6.5, "#4f8238"),
        // Gourds (Cucurbitaceae).
        new("cucumber", "Cucumber", "Castravete", "Cucumis sativus", "Cucurbitaceae", "vegetable", "vegetable", 0.4, 1.0, 0.4, 1.0, 55, "sow", "full", "tender", 6.0, 7.0, "#4c8a36"),
        new("courgette", "Courgette", "Dovlecel", "Cucurbita pepo", "Cucurbitaceae", "vegetable", "vegetable", 0.6, 1.0, 0.9, 1.2, 50, "sow", "full", "tender", 6.0, 7.5, "#3f7f34"),
        new("pumpkin", "Pumpkin", "Dovleac", "Cucurbita maxima", "Cucurbitaceae", "vegetable", "vegetable", 0.5, 3.0, 1.5, 2.0, 110, "sow", "full", "tender", 6.0, 7.5, "#4b8538"),
        new("melon", "Melon", "Pepene galben", "Cucumis melo", "Cucurbitaceae", "vegetable", "vegetable", 0.3, 1.5, 0.8, 1.5, 85, "sow", "full", "tender", 6.0, 7.0, "#558a3c"),
        new("watermelon", "Watermelon", "Pepene verde", "Citrullus lanatus", "Cucurbitaceae", "vegetable", "vegetable", 0.3, 2.0, 1.0, 2.0, 90, "sow", "full", "tender", 6.0, 7.0, "#4e8a3f"),
        // Legumes (Fabaceae).
        new("bush-bean", "Bush bean", "Fasole pitică", "Phaseolus vulgaris", "Fabaceae", "vegetable", "vegetable", 0.45, 0.3, 0.08, 0.45, 55, "sow", "full", "tender", 6.0, 7.0, "#4f8b3a"),
        new("pole-bean", "Climbing bean", "Fasole urcătoare", "Phaseolus vulgaris", "Fabaceae", "vegetable", "vegetable", 2.0, 0.4, 0.15, 0.8, 65, "sow", "full", "tender", 6.0, 7.0, "#4a8737"),
        new("pea", "Pea", "Mazăre", "Pisum sativum", "Fabaceae", "vegetable", "vegetable", 0.8, 0.2, 0.05, 0.5, 65, "sow", "full", "hardy", 6.0, 7.5, "#5d9a48"),
        new("broad-bean", "Broad bean", "Bob", "Vicia faba", "Fabaceae", "vegetable", "vegetable", 1.0, 0.3, 0.15, 0.5, 90, "sow", "full", "hardy", 6.0, 7.5, "#4d7f40"),
        new("soybean", "Soybean", "Soia", "Glycine max", "Fabaceae", "field", "vegetable", 0.8, 0.3, 0.05, 0.45, 110, "sow", "full", "tender", 6.0, 7.0, "#5a8d3a"),
        new("alfalfa", "Alfalfa", "Lucernă", "Medicago sativa", "Fabaceae", "field", "grain", 0.8, 0.1, 0.02, 0.125, 60, "sow", "full", "hardy", 6.5, 7.5, "#5f9a45"),
        // Onions and garlic (Amaryllidaceae).
        new("onion", "Onion", "Ceapă", "Allium cepa", "Amaryllidaceae", "vegetable", "vegetable", 0.4, 0.1, 0.1, 0.3, 100, "plant", "full", "hardy", 6.0, 7.0, "#6b9a52"),
        new("garlic", "Garlic", "Usturoi", "Allium sativum", "Amaryllidaceae", "vegetable", "vegetable", 0.5, 0.15, 0.12, 0.3, 240, "plant", "full", "hardy", 6.0, 7.5, "#6a9852"),
        new("leek", "Leek", "Praz", "Allium porrum", "Amaryllidaceae", "vegetable", "vegetable", 0.6, 0.15, 0.15, 0.4, 120, "transplant", "full", "hardy", 6.0, 7.5, "#5e8f58"),
        new("chives", "Chives", "Arpagic de frunze", "Allium schoenoprasum", "Amaryllidaceae", "herb", "vegetable", 0.3, 0.2, 0.2, 0.3, 80, "sow", "full", "hardy", 6.0, 7.0, "#5c9447"),
        // Cabbages (Brassicaceae).
        new("cabbage", "White cabbage", "Varză albă", "Brassica oleracea var. capitata", "Brassicaceae", "vegetable", "vegetable", 0.4, 0.6, 0.5, 0.7, 80, "transplant", "full", "hardy", 6.0, 7.5, "#7fa874"),
        new("red-cabbage", "Red cabbage", "Varză roșie", "Brassica oleracea var. capitata f. rubra", "Brassicaceae", "vegetable", "vegetable", 0.4, 0.6, 0.5, 0.7, 90, "transplant", "full", "hardy", 6.0, 7.5, "#6c5878"),
        new("cauliflower", "Cauliflower", "Conopidă", "Brassica oleracea var. botrytis", "Brassicaceae", "vegetable", "vegetable", 0.5, 0.6, 0.5, 0.7, 75, "transplant", "full", "half-hardy", 6.0, 7.5, "#78a06c"),
        new("broccoli", "Broccoli", "Broccoli", "Brassica oleracea var. italica", "Brassicaceae", "vegetable", "vegetable", 0.6, 0.6, 0.45, 0.7, 70, "transplant", "full", "hardy", 6.0, 7.5, "#577f52"),
        new("kohlrabi", "Kohlrabi", "Gulie", "Brassica oleracea var. gongylodes", "Brassicaceae", "vegetable", "vegetable", 0.4, 0.3, 0.25, 0.35, 55, "sow", "full", "hardy", 6.0, 7.5, "#86ad78"),
        new("kale", "Kale", "Kale", "Brassica oleracea var. sabellica", "Brassicaceae", "vegetable", "vegetable", 0.7, 0.6, 0.45, 0.6, 60, "transplant", "full", "hardy", 6.0, 7.5, "#4f7548"),
        new("radish", "Radish", "Ridiche de lună", "Raphanus sativus", "Brassicaceae", "vegetable", "vegetable", 0.2, 0.08, 0.04, 0.2, 28, "sow", "full", "hardy", 6.0, 7.0, "#6c9c4f"),
        new("black-radish", "Black radish", "Ridiche neagră", "Raphanus sativus var. niger", "Brassicaceae", "vegetable", "vegetable", 0.3, 0.15, 0.12, 0.35, 70, "sow", "full", "hardy", 6.0, 7.0, "#678f4c"),
        new("horseradish", "Horseradish", "Hrean", "Armoracia rusticana", "Brassicaceae", "vegetable", "vegetable", 0.8, 0.5, 0.4, 0.7, 180, "plant", "full", "hardy", 6.0, 7.5, "#5e8c48"),
        // Carrots and their kin (Apiaceae).
        new("carrot", "Carrot", "Morcov", "Daucus carota subsp. sativus", "Apiaceae", "vegetable", "vegetable", 0.35, 0.1, 0.05, 0.3, 75, "sow", "full", "hardy", 6.0, 6.8, "#5f9e3f"),
        new("root-parsley", "Root parsley", "Pătrunjel de rădăcină", "Petroselinum crispum var. tuberosum", "Apiaceae", "vegetable", "vegetable", 0.4, 0.15, 0.08, 0.35, 110, "sow", "full", "hardy", 6.0, 7.0, "#4f9338"),
        new("leaf-parsley", "Leaf parsley", "Pătrunjel de frunze", "Petroselinum crispum", "Apiaceae", "herb", "vegetable", 0.3, 0.2, 0.15, 0.3, 75, "sow", "partial", "hardy", 6.0, 7.0, "#4b9035"),
        new("parsnip", "Parsnip", "Păstârnac", "Pastinaca sativa", "Apiaceae", "vegetable", "vegetable", 0.5, 0.2, 0.1, 0.4, 120, "sow", "full", "hardy", 6.0, 7.0, "#5c9744"),
        new("celeriac", "Celeriac", "Țelină de rădăcină", "Apium graveolens var. rapaceum", "Apiaceae", "vegetable", "vegetable", 0.5, 0.4, 0.35, 0.5, 120, "transplant", "full", "half-hardy", 6.0, 7.0, "#5a9445"),
        new("dill", "Dill", "Mărar", "Anethum graveolens", "Apiaceae", "herb", "vegetable", 0.8, 0.2, 0.1, 0.3, 45, "sow", "full", "half-hardy", 5.5, 6.5, "#7aa85a"),
        new("lovage", "Lovage", "Leuștean", "Levisticum officinale", "Apiaceae", "herb", "vegetable", 1.5, 0.8, 0.6, 0.8, null, "perennial", "partial", "hardy", 6.0, 7.0, "#4a8a3c"),
        // Daisies (Asteraceae): lettuce, sunflower, tarragon; the flowers come below.
        new("lettuce", "Lettuce", "Salată", "Lactuca sativa", "Asteraceae", "vegetable", "vegetable", 0.25, 0.3, 0.25, 0.3, 50, "sow", "partial", "half-hardy", 6.0, 7.0, "#8cc061"),
        new("sunflower", "Sunflower", "Floarea-soarelui", "Helianthus annuus", "Asteraceae", "field", "flower", 2.0, 0.5, 0.25, 0.7, 100, "sow", "full", "tender", 6.0, 7.5, "#4f8a35", "#f2c014"),
        new("tarragon", "Tarragon", "Tarhon", "Artemisia dracunculus", "Asteraceae", "herb", "vegetable", 0.8, 0.5, 0.45, 0.6, null, "perennial", "full", "hardy", 6.0, 7.5, "#5f8c4a"),
        // Beets and spinach (Amaranthaceae).
        new("beetroot", "Beetroot", "Sfeclă roșie", "Beta vulgaris", "Amaranthaceae", "vegetable", "vegetable", 0.35, 0.2, 0.1, 0.3, 60, "sow", "full", "half-hardy", 6.0, 7.5, "#5b7f3c"),
        new("spinach", "Spinach", "Spanac", "Spinacia oleracea", "Amaranthaceae", "vegetable", "vegetable", 0.25, 0.2, 0.08, 0.3, 45, "sow", "partial", "hardy", 6.5, 7.5, "#3e7a32"),
        new("chard", "Swiss chard", "Mangold", "Beta vulgaris subsp. vulgaris (Cicla group)", "Amaranthaceae", "vegetable", "vegetable", 0.5, 0.35, 0.3, 0.45, 55, "sow", "partial", "hardy", 6.0, 7.5, "#467f36"),
        new("orache", "Orache", "Lobodă", "Atriplex hortensis", "Amaranthaceae", "vegetable", "vegetable", 1.2, 0.3, 0.2, 0.4, 45, "sow", "full", "half-hardy", 6.0, 7.5, "#7d8f45"),
        // Grasses (Poaceae).
        new("maize", "Maize", "Porumb", "Zea mays", "Poaceae", "field", "maize", 2.5, 0.5, 0.2, 0.7, 120, "sow", "full", "tender", 5.8, 7.0, "#4e8a33"),
        new("sweet-corn", "Sweet corn", "Porumb dulce", "Zea mays convar. saccharata", "Poaceae", "vegetable", "maize", 1.8, 0.4, 0.25, 0.75, 80, "sow", "full", "tender", 5.8, 7.0, "#55913a"),
        new("winter-wheat", "Winter wheat", "Grâu de toamnă", "Triticum aestivum", "Poaceae", "field", "grain", 0.9, 0.05, 0.02, 0.125, 270, "sow", "full", "hardy", 6.0, 7.5, "#a8a04a"),
        new("barley", "Barley", "Orz", "Hordeum vulgare", "Poaceae", "field", "grain", 0.8, 0.05, 0.02, 0.125, 240, "sow", "full", "hardy", 6.0, 7.5, "#a39a52"),
        // Herbs (Lamiaceae).
        new("basil", "Basil", "Busuioc", "Ocimum basilicum", "Lamiaceae", "herb", "vegetable", 0.45, 0.3, 0.25, 0.35, 60, "transplant", "full", "tender", 6.0, 7.5, "#4f9a3c"),
        new("thyme", "Thyme", "Cimbrișor", "Thymus vulgaris", "Lamiaceae", "herb", "vegetable", 0.3, 0.3, 0.25, 0.4, null, "perennial", "full", "hardy", 6.0, 8.0, "#6f8a5a"),
        new("savory", "Summer savory", "Cimbru", "Satureja hortensis", "Lamiaceae", "herb", "vegetable", 0.35, 0.2, 0.15, 0.3, 60, "sow", "full", "half-hardy", 6.0, 7.5, "#6c8e55"),
        new("mint", "Mint", "Mentă", "Mentha spicata", "Lamiaceae", "herb", "vegetable", 0.5, 0.5, 0.4, 0.5, null, "perennial", "partial", "hardy", 6.0, 7.0, "#4c9a4a"),
        new("oregano", "Oregano", "Oregano", "Origanum vulgare", "Lamiaceae", "herb", "vegetable", 0.5, 0.4, 0.3, 0.45, null, "perennial", "full", "hardy", 6.0, 8.0, "#5f8a4a"),
        new("sage", "Sage", "Salvie", "Salvia officinalis", "Lamiaceae", "herb", "vegetable", 0.6, 0.6, 0.45, 0.6, null, "perennial", "full", "hardy", 6.0, 7.5, "#8a9a78"),
        new("lemon-balm", "Lemon balm", "Roiniță", "Melissa officinalis", "Lamiaceae", "herb", "vegetable", 0.7, 0.5, 0.45, 0.6, null, "perennial", "partial", "hardy", 6.0, 7.5, "#6aa04c"),
        new("lavender", "Lavender", "Lavandă", "Lavandula angustifolia", "Lamiaceae", "flower", "flower", 0.6, 0.6, 0.45, 0.9, null, "perennial", "full", "hardy", 6.5, 8.0, "#7d927a", "#8a6fc0"),
        // Fruit.
        new("strawberry", "Strawberry", "Căpșun", "Fragaria × ananassa", "Rosaceae", "fruit", "vegetable", 0.25, 0.35, 0.3, 0.6, 90, "plant", "full", "hardy", 5.5, 6.5, "#3f8a3a"),
        // Flowers.
        new("marigold", "Marigold", "Crăițe", "Tagetes patula", "Asteraceae", "flower", "flower", 0.3, 0.25, 0.25, 0.3, 60, "sow", "full", "tender", 6.0, 7.0, "#4c8236", "#f08a1c"),
        new("calendula", "Pot marigold", "Gălbenele", "Calendula officinalis", "Asteraceae", "flower", "flower", 0.5, 0.3, 0.25, 0.3, 55, "sow", "full", "hardy", 6.0, 7.0, "#5a8c3e", "#f5a623"),
        new("zinnia", "Zinnia", "Cârciumărese", "Zinnia elegans", "Asteraceae", "flower", "flower", 0.6, 0.3, 0.25, 0.4, 70, "sow", "full", "tender", 5.5, 7.5, "#4f8a3a", "#d6336c"),
        new("cosmos", "Cosmos", "Cosmos", "Cosmos bipinnatus", "Asteraceae", "flower", "flower", 1.2, 0.45, 0.35, 0.5, 80, "sow", "full", "tender", 6.0, 7.5, "#5c9a40", "#e88ac0"),
        new("dahlia", "Dahlia", "Dalie", "Dahlia × hortensis", "Asteraceae", "flower", "flower", 1.2, 0.6, 0.6, 0.8, 100, "plant", "full", "tender", 6.0, 7.5, "#3f7a35", "#c2185b"),
        new("china-aster", "China aster", "Ruji", "Callistephus chinensis", "Asteraceae", "flower", "flower", 0.6, 0.3, 0.25, 0.35, 110, "sow", "full", "half-hardy", 6.0, 7.5, "#4e8a3c", "#7e57c2"),
        new("chrysanthemum", "Chrysanthemum", "Crizantemă", "Chrysanthemum × morifolium", "Asteraceae", "flower", "flower", 0.7, 0.5, 0.45, 0.6, null, "perennial", "full", "hardy", 6.0, 7.0, "#456f3a", "#f4c430"),
        new("cornflower", "Cornflower", "Albăstrea", "Centaurea cyanus", "Asteraceae", "flower", "flower", 0.6, 0.25, 0.2, 0.3, 75, "sow", "full", "hardy", 6.0, 7.5, "#7a9a6a", "#3f6fd8"),
        new("petunia", "Petunia", "Petunie", "Petunia × atkinsiana", "Solanaceae", "flower", "flower", 0.3, 0.35, 0.25, 0.3, 75, "transplant", "full", "tender", 6.0, 7.0, "#4f8a3c", "#9c3fb5"),
        new("rose", "Rose", "Trandafir", "Rosa", "Rosaceae", "flower", "flower", 1.0, 0.8, 0.6, 1.0, null, "perennial", "full", "hardy", 6.0, 7.0, "#3b6b33", "#c62828"),
        new("tulip", "Tulip", "Lalea", "Tulipa gesneriana", "Liliaceae", "flower", "flower", 0.4, 0.12, 0.12, 0.2, 180, "plant", "full", "hardy", 6.0, 7.0, "#5a8f5a", "#e53935"),
        new("daffodil", "Daffodil", "Narcisă", "Narcissus pseudonarcissus", "Amaryllidaceae", "flower", "flower", 0.4, 0.15, 0.12, 0.2, 180, "plant", "full", "hardy", 6.0, 7.0, "#5f9460", "#f7d33c"),
        new("hyacinth", "Hyacinth", "Zambilă", "Hyacinthus orientalis", "Asparagaceae", "flower", "flower", 0.25, 0.15, 0.12, 0.2, 170, "plant", "full", "hardy", 6.0, 7.0, "#5c9160", "#5c6bc0"),
        new("snapdragon", "Snapdragon", "Gura-leului", "Antirrhinum majus", "Plantaginaceae", "flower", "flower", 0.6, 0.3, 0.25, 0.3, 100, "transplant", "full", "half-hardy", 6.0, 7.0, "#4f8a40", "#ec6a9a"),
        new("nasturtium", "Nasturtium", "Condurul-doamnei", "Tropaeolum majus", "Tropaeolaceae", "flower", "flower", 0.3, 0.6, 0.3, 0.5, 55, "sow", "full", "tender", 6.0, 7.5, "#6a9a4a", "#ef6c00"),
        new("pelargonium", "Geranium (pelargonium)", "Mușcată", "Pelargonium × hortorum", "Geraniaceae", "flower", "flower", 0.4, 0.35, 0.3, 0.4, null, "perennial", "full", "tender", 6.0, 7.0, "#4f8040", "#e53950"),
        new("peony", "Peony", "Bujor", "Paeonia lactiflora", "Paeoniaceae", "flower", "flower", 0.9, 0.9, 0.9, 1.0, null, "perennial", "full", "hardy", 6.5, 7.5, "#3f6f3a", "#f06292"),
    ];

    /// <summary>The shipped crop of a key, or null.</summary>
    public static Crop? Shipped(string? key) => key is null ? null : Builtin.FirstOrDefault(c => c.Key == key);

    /// <summary>The project's own crops (its <see cref="Class"/> resources), each read from its attributes; a broken one left out.</summary>
    public static IEnumerable<(Entity Entity, Crop Crop)> Project(IModelView m)
    {
        foreach (var e in m.OfClass(Class))
            if (Read(e.Attrs, Shipped(e.Str("key"))) is { } c) yield return (e, c);
    }

    /// <summary>The library as the project has it: the shipped crops, each replaced by the project's crop of its key, then the project's new ones.</summary>
    public static List<Crop> Library(IModelView m)
    {
        var own = Project(m).Select(x => x.Crop).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.First());
        var list = Builtin.Select(c => own.GetValueOrDefault(c.Key) ?? c).ToList();
        list.AddRange(own.Values.Where(c => Shipped(c.Key) == null).OrderBy(c => c.Name, StringComparer.CurrentCulture));
        return list;
    }

    /// <summary>A crop by key: the project's, else the shipped one, else null.</summary>
    public static Crop? Find(IModelView m, string? key)
    {
        if (key is not { Length: > 0 }) return null;
        foreach (var (_, c) in Project(m)) if (c.Key == key) return c;
        return Shipped(key);
    }

    /// <summary>A crop whose key nothing knows: drawn and counted as a generic vegetable, its key its name.</summary>
    public static Crop Unknown(string key) =>
        new(key, key, key, null, "", "vegetable", "vegetable", 0.4, 0.3, 0.3, 0.5, null, "sow", "full", "half-hardy", 6.0, 7.0, "#5a9440");

    /// <summary>The key a user's crop gets from its name: lower case letters, digits and dashes.</summary>
    public static string KeyOf(string name)
    {
        var s = new string([.. name.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            .Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            .Select(ch => char.IsLetterOrDigit(ch) ? ch : '-')]);
        while (s.Contains("--")) s = s.Replace("--", "-");
        s = s.Trim('-');
        return s.Length > 0 ? s : "crop";
    }

    /// <summary>
    /// A crop from JSON (a command's or a project resource's attributes): every field checked; one left out taken from
    /// <paramref name="basis"/> (the shipped crop of the same key, or the crop being changed). Null without a name.
    /// </summary>
    public static Crop? Read(JsonObject o, Crop? basis = null)
    {
        var name = ((string?)o["name"])?.Trim() is { Length: > 0 } n ? n : basis?.Name;
        if (name is null) return null;
        var key = ((string?)o["key"])?.Trim() is { Length: > 0 } k ? KeyOf(k) : basis?.Key ?? KeyOf(name);
        string Text(string f, string? fallback) => ((string?)o[f])?.Trim() is { Length: > 0 } v ? v : fallback ?? "";
        string? Opt(string f, string? fallback) => o.ContainsKey(f) ? ((string?)o[f])?.Trim() is { Length: > 0 } v ? v : null : fallback;
        string Choice(string f, string[] of, string fallback) => (string?)o[f] is { } v && of.Contains(v) ? v : fallback;
        double Size(string f, double fallback, double min, double max) => Json.Number(o[f]) is { } v && double.IsFinite(v) ? Math.Clamp(v, min, max) : fallback;
        int? days = o.ContainsKey("days")
            ? Json.Number(o["days"]) is { } d && d > 0 ? (int)Math.Clamp(Math.Round(d), 1, 1000) : null
            : basis?.Days;
        var phMin = Size("phMin", basis?.PhMin ?? 6, 3, 10);
        var phMax = Size("phMax", basis?.PhMax ?? 7, 3, 10);
        if (phMax < phMin) (phMin, phMax) = (phMax, phMin);
        return new Crop(key, name, Text("ro", basis?.Ro ?? name), Opt("latin", basis?.Latin), Text("family", basis?.Family),
            Choice("group", Groups, basis?.Group ?? "vegetable"), Choice("habit", Habits, basis?.Habit ?? "vegetable"),
            Size("height", basis?.Height ?? 0.4, 0.01, 30), Size("spread", basis?.Spread ?? 0.3, 0.01, 20),
            Size("inRow", basis?.InRow ?? 0.3, Beds.MinSpacing, 50), Size("between", basis?.Between ?? 0.5, Beds.MinSpacing, 50),
            days, Choice("from", Froms, basis?.From ?? "sow"), Choice("sun", Suns, basis?.Sun ?? "full"), Choice("frost", Frosts, basis?.Frost ?? "half-hardy"),
            phMin, phMax, Colour((string?)o["color"]) ?? basis?.Color ?? "#5a9440", o.ContainsKey("bloom") ? Colour((string?)o["bloom"]) : basis?.Bloom);
    }

    static string? Colour(string? s) => s is { Length: 7 } && s[0] == '#' && s.Skip(1).All(Uri.IsHexDigit) ? s.ToLowerInvariant() : null;

    /// <summary>A crop as JSON: what the library sends the interface and what a project resource keeps.</summary>
    public static JsonObject ToJson(Crop c, string? source = null)
    {
        var o = new JsonObject
        {
            ["key"] = c.Key, ["name"] = c.Name, ["ro"] = c.Ro, ["latin"] = c.Latin, ["family"] = c.Family, ["group"] = c.Group, ["habit"] = c.Habit,
            ["height"] = c.Height, ["spread"] = c.Spread, ["inRow"] = c.InRow, ["between"] = c.Between,
            ["days"] = c.Days, ["from"] = c.From, ["sun"] = c.Sun, ["frost"] = c.Frost, ["phMin"] = c.PhMin, ["phMax"] = c.PhMax,
            ["color"] = c.Color, ["bloom"] = c.Bloom,
        };
        if (source != null) o["source"] = source;
        return o;
    }
}
