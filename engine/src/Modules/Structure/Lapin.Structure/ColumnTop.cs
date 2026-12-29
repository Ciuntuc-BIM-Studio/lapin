using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Structure;

/// <summary>
/// A column's top level (in-app report #391, decision 4980), in a wall's words (<c>WallTop</c>): <c>top</c> is <c>"above"</c> (the
/// top of its own storey, where the level above starts, as a beam's top offset is measured), a storey's id, or missing
/// (unconnected: its own height, its type's, else its storey's, as before); <c>topOffset</c> is added to the level it goes to.
/// A <c>topOffset</c> with no <c>top</c> (as the Column tool's Top offset wrote it before, decision 4931) is a top on the storey
/// above. The height is worked out on every ask: the level plus the offset, less the column's base (its storey's level plus its
/// base offset). A top that is gone (its storey deleted by a path that did not let the column go) or at or under its base leaves
/// the column its unconnected height, and the column says so; a command that would put it there is refused.
/// </summary>
public static class ColumnTop
{
    public const string Key = "top";
    public const string OffsetKey = "topOffset";
    public const string Above = "above";
    public const string Unconnected = "unconnected";
    /// <summary>The least a column's top may stand over its base (m).</summary>
    public const double MinHeight = 0.01;

    /// <summary>The column's top as it holds it: <see cref="Above"/>, a storey's id, or null (unconnected).</summary>
    public static string? Of(Entity column) =>
        column.Str(Key) is { Length: > 0 } t ? t : column.Attrs[OffsetKey] is not null ? Above : null;

    /// <summary>The column's base: its storey's level plus its base offset.</summary>
    public static double Base(IModelView m, Entity column) => Place.Elevation(m, column) + column.Num("baseOffset");

    /// <summary>The storey a top named goes to (null: the storey above, unconnected, or a storey that is gone).</summary>
    public static Entity? Named(IModelView m, Entity column) =>
        Of(column) is { } top && top != Above && m.Get(top) is { Class: IfcClass.BuildingStorey } s ? s : null;

    /// <summary>The level (absolute) the column's top is asked at, its offset in; null when unconnected or when its storey is gone.</summary>
    public static double? Level(IModelView m, Entity column)
    {
        var top = Of(column);
        if (top == null) return null;
        double? level = top == Above
            ? Place.Elevation(m, column) + Place.StoreyHeight(m, column)
            : Named(m, column)?.Num("elevation");
        return level + column.Num(OffsetKey);
    }

    /// <summary>The height the column's top asks for (null: unconnected, or its storey is gone).</summary>
    public static double? Asked(IModelView m, Entity column) => Level(m, column) is { } level ? level - Base(m, column) : null;

    /// <summary>What an unconnected column stands to: its own height, its type's, its storey's.</summary>
    public static double Own(IModelView m, Entity column, Entity? type) =>
        column.NumOrNull("height") ?? type?.NumOrNull("height") ?? Place.StoreyHeight(m, column);

    /// <summary>The column's height: to its top's level, when it has one at least <see cref="MinHeight"/> over its base; else its own.</summary>
    public static double Height(IModelView m, Entity column, Entity? type) =>
        Asked(m, column) is { } h && h >= MinHeight ? h : Own(m, column, type);

    /// <summary>What is wrong with the column's top (for the Problems panel); null when nothing is.</summary>
    public static string? Problem(IModelView m, Entity column)
    {
        var top = Of(column);
        if (top == null) return null;
        if (top != Above && Named(m, column) == null) return "The storey its top level went to is gone: it keeps its own height.";
        if (Asked(m, column) is { } h && h < MinHeight) return "Its top level and top offset put its top at or under its base: it keeps its own height.";
        return null;
    }

    static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Refused, naming the column, when its top would stand at or under its base.</summary>
    public static void Check(IModelView m, Entity column)
    {
        if (Of(column) is { } top && top != Above && Named(m, column) == null) throw new CommandException("A column's top level is the storey above, a storey of the project, or unconnected.");
        if (Asked(m, column) is { } h && h < MinHeight)
            throw new CommandException($"„{column.Name}”: its top would be at or under its base ({Fmt(Level(m, column)!.Value)} m against {Fmt(Base(m, column))} m). Choose a storey higher up, or a smaller top offset.");
    }

    /// <summary>
    /// A new column's top (addColumn): the one asked (<c>top</c>: "above", a storey's id, null or "unconnected"), else the storey
    /// above when a top offset is given, else unconnected when a height is given or its type has one, else the storey above (whatever its base offset: its top stays on the level, as a wall's).
    /// </summary>
    public static string? ForNew(JsonObject a, Entity type)
    {
        if (a.ContainsKey(Key)) return (string?)a[Key] is { Length: > 0 } t && t != Unconnected ? t : null;
        if (Json.Number(a[OffsetKey]) != null) return Above;
        if (Json.Number(a["height"]) != null || type.NumOrNull("height") != null) return null;
        return Above;
    }

    /// <summary>
    /// After a column's attributes were changed by hand (element.update): a top let go keeps the height the column had (as its own),
    /// a height typed on a connected column lets its top go at that height (as a wall's), and a top or offset that would put the
    /// column's top at or under its base is refused. Null: nothing to change.
    /// </summary>
    public static JsonObject? Updated(IModelView m, Entity before, Entity after)
    {
        // The top level set to Unconnected (its key taken off): its offset goes with it, or the offset alone would keep it on the storey above.
        if (before.Str(Key) != null && after.Str(Key) == null && after.Attrs[OffsetKey] != null)
        {
            var off = after.CloneAttrs();
            off.Remove(OffsetKey);
            after = after.With(attrs: off);
            if (Updated(m, before, after) is { } more) return more;
            return off;
        }
        var (wasTop, nowTop) = (Of(before), Of(after));
        var heightTyped = before.NumOrNull("height") != after.NumOrNull("height") && after.NumOrNull("height") != null;
        if (wasTop != null && nowTop != null && heightTyped)
        {
            var attrs = after.CloneAttrs();
            attrs.Remove(Key);
            attrs.Remove(OffsetKey);
            return attrs;
        }
        // Only a top held as such: a top offset alone cleared gives the column its height back (decision 4931).
        if (wasTop != null && nowTop == null && before.Str(Key) != null && after.NumOrNull("height") == null)
        {
            var attrs = after.CloneAttrs();
            attrs["height"] = Math.Round(Height(m, before, Place.TypeOf(m, before.Id)), 6);
            return attrs;
        }
        if (nowTop != null && (wasTop != nowTop || before.NumOrNull(OffsetKey) != after.NumOrNull(OffsetKey))) Check(m, after);
        return null;
    }

    /// <summary>
    /// Before a storey goes: each column whose top goes to it by name is let go, keeping the height it has now. Returns how many.
    /// </summary>
    public static int Release(IEdit edit, Entity storey)
    {
        var n = 0;
        foreach (var column in edit.Model.OfClass(IfcClass.Column).Where(c => c.Str(Key) == storey.Id).ToList())
        {
            var attrs = column.CloneAttrs();
            attrs["height"] = Math.Round(Height(edit.Model, column, Place.TypeOf(edit.Model, column.Id)), 6);
            attrs.Remove(Key);
            attrs.Remove(OffsetKey);
            edit.Replace(column.With(attrs: attrs));
            n++;
        }
        return n;
    }
}

/// <summary>
/// A column's top level kept with what happens to storeys (decision 4980): a storey its top went to by name deleted lets it go at
/// the height it had; a column with a top typed by hand checked, its height kept when let go; copied to other storeys, a top named
/// goes as many storeys up from the copy's storey as the original's went from its own (else the copy stands at the original's height).
/// </summary>
sealed class ColumnTopFollowers : IDeletion, IElementUpdate, IStoreyCopy
{
    public bool Delete(ICommandContext ctx, string id)
    {
        if (ctx.Model.Get(id) is { Class: IfcClass.BuildingStorey } storey) ColumnTop.Release(ctx, storey);
        return false;
    }

    public void Updated(ICommandContext ctx, Entity before, Entity after)
    {
        if (after.Class != IfcClass.Column) return;
        if (ColumnTop.Updated(ctx.Model, before, after) is { } attrs) ctx.Replace(after.With(attrs: attrs));
    }

    public void Copied(ICommandContext ctx, StoreyCopyStep step)
    {
        var m = ctx.Model;
        foreach (var (o, c) in step.Map)
        {
            if (m.Get(c) is not { Class: IfcClass.Column } copy || copy.Str(ColumnTop.Key) is not { } top || top == ColumnTop.Above) continue;
            if (m.Get(o) is not { } original || Spatial.StoreyOf(m, original.Id) is not { } from) continue;
            var storeys = Spatial.Storeys(m).ToList();
            var (i, j, k) = (storeys.FindIndex(s => s.Id == from.Id), storeys.FindIndex(s => s.Id == top), storeys.FindIndex(s => s.Id == step.Target.Id));
            var attrs = copy.CloneAttrs();
            if (i >= 0 && j >= 0 && k >= 0 && k + (j - i) is var n && n >= 0 && n < storeys.Count && n != k) attrs[ColumnTop.Key] = storeys[n].Id;
            else
            {
                attrs["height"] = Math.Round(ColumnTop.Height(m, original, Place.TypeOf(m, original.Id)), 6);
                attrs.Remove(ColumnTop.Key);
                attrs.Remove(ColumnTop.OffsetKey);
            }
            ctx.Replace(copy.With(attrs: attrs));
        }
    }
}

/// <summary>
/// A column saved before a column had a top level (decision 4980) that stands to its storey's top, with no height of its own nor
/// its type's and no base offset, is written as a column on the storey above: it stands where it stood, and its Properties say
/// what it does. One with a height, or a base offset (its top moved with its base, decision 951), stays unconnected. Derived, so it
/// needs no mark.
/// </summary>
public sealed class ColumnTopUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        Dictionary<string, Entity>? byId = null;
        Dictionary<string, string>? typeOf = null;
        List<Entity>? changed = null;
        for (var i = 0; i < entities.Count; i++)
        {
            var e = entities[i];
            if (e.Class != IfcClass.Column || e.Attrs[ColumnTop.Key] != null || e.Attrs[ColumnTop.OffsetKey] != null || e.Attrs["height"] != null) continue;
            if (Math.Abs(e.Num("baseOffset")) > 1e-12 || StoredBodies.Has(e)) continue;
            byId ??= entities.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First());
            typeOf ??= relations.Where(r => r.Class == IfcClass.RelDefinesByType).SelectMany(r => r.Related.Select(x => (x, r.Relating)))
                .GroupBy(p => p.x).ToDictionary(g => g.Key, g => g.First().Relating);
            if (typeOf.TryGetValue(e.Id, out var t) && byId.TryGetValue(t, out var type) && type.NumOrNull("height") != null) continue;
            changed ??= [.. entities];
            var attrs = e.CloneAttrs();
            attrs[ColumnTop.Key] = ColumnTop.Above;
            changed[i] = e.With(attrs: attrs);
        }
        return (changed ?? entities, relations);
    }
}

/// <summary>The columns a level leaves without a height (forum topic 404, decision 4983): their top level at or under their base.</summary>
sealed class ColumnLevelHeights : ILevelHeights
{
    public IEnumerable<Entity> Collapsed(IModelView m) =>
        m.OfClass(IfcClass.Column).Where(c => ColumnTop.Asked(m, c) is { } h && h < ColumnTop.MinHeight);
}
