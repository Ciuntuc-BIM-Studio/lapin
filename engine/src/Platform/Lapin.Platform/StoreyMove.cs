using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The heights a module's element keeps relative to its storey: each
/// attribute, and whether it counts from the storey's floor (a wall's base
/// offset) or from its top (a beam's top offset, a roof's wall plate).
/// </summary>
public interface IStoreyLevels
{
    IEnumerable<(string Key, bool FromTop)> LevelsOf(Entity e);
}

/// <summary>
/// An element whose heights are not its storey's but absolute, measured down
/// from a datum it keeps (a terrain: its points' heights less its datum).
/// Moved with the storey, the datum changes by the difference, so it rises or
/// falls with the level as the rest do (report #43); kept in place, it stays.
/// </summary>
public interface IStoreyDatum
{
    IEnumerable<string> DatumsOf(Entity e);
}

/// <summary>What keeps its height in the world rather than from its storey (a Studio primitive's point): moved up or down with the storey it goes to.</summary>
public interface IStoreyShift
{
    /// <summary>The element's attributes raised by <paramref name="dz"/>; null when it reads its height from its storey.</summary>
    JsonObject? Shifted(Entity e, double dz);

    /// <summary>The same, knowing the model (a solid sketched on a reference plane, not on its storey's plan, holds its height in the world).</summary>
    JsonObject? Shifted(IModelView m, Entity e, double dz) => Shifted(e, dz);
}

/// <summary>
/// Moving elements to another storey (the old Lapin's Move to storey): each
/// leaves its storey for the target, with what it hosts (its openings' doors
/// and windows) and the parts it aggregates. Kept with the storey (the
/// default), its heights stay as they were, so it moves with the level: a wall
/// drawn on the ground floor stands on the first floor. Kept in place, its
/// heights change by the difference, so it stays where it was in space. Joins
/// to elements left behind go.
/// </summary>
public static class StoreyMove
{
    public static void Register(IModuleRegistry r)
    {
        r.Command("element.moveToStorey", "Move to storey", (ctx, a) =>
        {
            var target = Spatial.Require(ctx.Model, (string?)a["storeyId"], IfcClass.BuildingStorey);
            var keep = (string?)a["keep"] ?? "storey";
            if (keep is not ("storey" or "world")) throw new CommandException("Keep the elements with the storey (storey) or where they are (world).");
            var given = Args.Ids(a).Distinct().ToList();
            if (given.Count == 0) throw new CommandException("Select what to move to another storey.");
            // What a module drives (its groups whole) it sends there in its own terms, or refuses (docs/overrides.md, Driven elements).
            var driven = Driven.Before(ctx, new DrivenEdit("element.moveToStorey", given, a) { Storeys = [target.Id] });
            // A group goes as its members (forum topic 602, decision 4284: an imported mesh's group, classed Furniture, stands on
            // its members' storey, so it was offered and refused); the group itself stays, theirs.
            var (ids, groups) = Groups.Expand(ctx.Model, Driven.Rest(given, driven));
            ids = Driven.Rest(ids, driven);
            if (ids.Count == 0)
            {
                if (groups.Count > 0 && driven.Handled.Count == 0) throw new CommandException("The group has nothing on a storey to move.");
                return new JsonObject { ["moved"] = new JsonArray() };
            }
            var fromGroup = ids.Except(given).ToHashSet();
            var picked = ids.Select(id => ctx.Model.Get(id) ?? throw new CommandException($"There is no {id}.")).ToList();
            // A pinned element stays on its storey (decision 449).
            Pins.Refuse(picked);
            var moving = new List<Entity>();
            foreach (var e in picked)
            {
                // A door or window goes with its wall (a group's door whose wall is not in it stays with the wall).
                if (Host(ctx.Model, e) is { } host)
                {
                    if (!ids.Contains(host.Id) && !fromGroup.Contains(e.Id)) throw new CommandException($"„{e.Name}” moves with „{host.Name}”: move that.");
                    continue;
                }
                if (Spatial.StoreyOf(ctx.Model, e.Id) is null)
                {
                    // A group's member drawn on a view (a line, a text) has no storey to leave.
                    if (fromGroup.Contains(e.Id)) continue;
                    throw new CommandException($"„{e.Name}” is on no storey.");
                }
                moving.Add(e);
            }
            if (moving.Count == 0) throw new CommandException("The group has nothing on a storey to move.");
            // What is attached to them goes with them (a void cut into a solid's face; decision 916's Move to storey, 1136).
            var taken = moving.Select(e => e.Id).ToHashSet();
            foreach (var id in ElementTransform.WithAttached(ctx, [.. taken], copy: false))
                if (!taken.Contains(id) && ctx.Model.Get(id) is { } extra && Spatial.StoreyOf(ctx.Model, id) != null) moving.Add(extra);
            return new JsonObject { ["moved"] = Move(ctx, moving, target, keep) };
        });

        // A copy of a storey, right above it, with its height; the storeys above move up by that height (their
        // elements follow: heights are relative). With contents, every element on it is copied (with what it hosts)
        // and put on the new storey as Copy to storeys puts it, its links and joins made again among the copies, its groups as
        // groups; a BIM file's reference is not copied: it is returned in skipped ({id, name, why: "reference"}).
        r.Command("storey.duplicate", "Duplicate storey", (ctx, a) =>
        {
            var src = Spatial.Require(ctx.Model, (string?)a["id"], IfcClass.BuildingStorey);
            var withContents = !(a["withContents"] is JsonValue wv && wv.TryGetValue<bool>(out var w) && !w);
            var h = src.Num("height", 3);
            var elev = src.Num("elevation");
            foreach (var s in Spatial.Storeys(ctx.Model).Where(s => s.Id != src.Id && s.Num("elevation") > elev + 1e-9).ToList())
            {
                var sa = s.CloneAttrs();
                sa["elevation"] = s.Num("elevation") + h;
                ctx.Replace(s.With(attrs: sa));
            }
            var attrs = src.CloneAttrs();
            attrs["elevation"] = elev + h;
            attrs["height"] = h;
            var storey = new Entity(ctx.NewId(), IfcClass.BuildingStorey, (string?)a["name"] is { Length: > 0 } nm ? nm : Views.CopyName(ctx.Model, src.Name, IfcClass.BuildingStorey), attrs);
            ctx.Add(storey);
            ctx.Relate(IfcClass.RelAggregates, Spatial.EnsureBuilding(ctx).Id, storey.Id);
            var copied = new JsonArray();
            var skipped = new JsonArray();
            if (withContents)
            {
                // What a wall hosts goes with its copy, a part with its assembly; a mesh's body (an OBJ's, a GLB's, a script's) is
                // copied as Copy to storeys copies it, raised with the level, and a reference from a BIM file (IFC, Fragments, BOS)
                // stays where the file put it, reported as skipped (decision 4302).
                var on = ctx.Model.RelatedOf(src.Id, IfcClass.RelContainedInSpatialStructure).Select(e => e.Id).ToHashSet();
                var candidates = ctx.Model.RelatedOf(src.Id, IfcClass.RelContainedInSpatialStructure)
                    .Where(e => Host(ctx.Model, e) == null && ctx.Model.RelatingOf(e.Id, IfcClass.RelVoidsElement) == null
                        && !(StoreyCopy.AssemblyOf(ctx.Model, e) is { } whole && on.Contains(whole.Id))).ToList();
                foreach (var e in candidates.Where(StoredBodies.FromBimFile))
                    skipped.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["why"] = "reference" });
                var originals = candidates.Where(e => !StoredBodies.FromBimFile(e)).ToList();
                // What a module drives it copies there in its own terms (its groups among them), or refuses (docs/overrides.md, Driven elements).
                var ownGroups = originals.Select(e => Groups.Of(ctx.Model, e.Id)?.Id).OfType<string>().Distinct().ToList();
                var driven = Driven.Before(ctx, new DrivenEdit("storey.duplicate", [.. ownGroups, .. originals.Select(e => e.Id)], a) { Storeys = [storey.Id] });
                originals = originals.Where(e => !driven.Handled.Contains(e.Id)).ToList();
                // A group whose members all stand on the storey (and go) is made again of their copies, as Copy to storeys makes it.
                var going = originals.Select(e => e.Id).ToHashSet();
                var groups = ownGroups.Where(g => !driven.Handled.Contains(g) && Groups.MembersOf(ctx.Model, g).ToList() is { Count: > 0 } ms
                    && ms.All(x => going.Contains(x) || (on.Contains(x) && ctx.Model.Get(x) is { } me && Host(ctx.Model, me) is { } h && going.Contains(h.Id)))).ToList();
                // Copied as Copy to storeys copies (audit 15.11.2026): a copy names the copies of what its original named (a wall
                // its roof, a finish its room), what hangs on a host goes with its host once (a roof's downpipes), the joins among
                // the copies are made again, and the modules put right what climbs to the storey above (a stair's opening).
                var hooks = ctx.Services.All<IStoreyCopy>().ToList();
                var (tops, twins, _) = StoreyCopy.CopyOnto(ctx, originals, [], storey, "storey", hosted: true, relations: true, groups: groups, hooks,
                    hooks.SelectMany(h => h.RelationKeys).ToHashSet(), inserted: true);
                foreach (var id in tops) if (ctx.Model.Get(id) != null) copied.Add((JsonNode)id);
                foreach (var t in twins.Values) if (ctx.Model.Get(t) != null) copied.Add((JsonNode)t);
            }
            return new JsonObject { ["id"] = storey.Id, ["copied"] = copied, ["skipped"] = skipped };
        });
    }

    /// <summary>The elements (and what they host and aggregate) to <paramref name="target"/>, kept with the storey or where they are; the ids moved.</summary>
    public static JsonArray Move(ICommandContext ctx, IReadOnlyList<Entity> moving, Entity target, string keep)
    {
        {
            // With what it hosts and aggregates.
            var all = new List<Entity>();
            var seen = new HashSet<string>();
            void Take(Entity e)
            {
                if (!seen.Add(e.Id)) return;
                all.Add(e);
                foreach (var o in ctx.Model.RelatedOf(e.Id, IfcClass.RelVoidsElement))
                {
                    // What the element hosts goes with it: a door in its opening, a wall sweep (decision 297; an opening, on no storey, is left alone).
                    if (o.Class != IfcClass.OpeningElement) Take(o);
                    foreach (var fill in ctx.Model.RelatedOf(o.Id, IfcClass.RelFillsElement)) Take(fill);
                }
                foreach (var part in ctx.Model.RelatedOf(e.Id, IfcClass.RelAggregates)) Take(part);
            }
            foreach (var e in moving) Take(e);
            var moved = new JsonArray();
            var placements = ctx.Services.All<IElementPlacement>().ToList();
            foreach (var e in all)
            {
                if (Spatial.StoreyOf(ctx.Model, e.Id) is not { } from || from.Id == target.Id) continue;
                // Kept with the storey, what is drawn from a sketch on its storey's plan (a Studio solid) takes the sketch to
                // the target's plan, as Copy to storeys does, so it stands on the target's level (decision 1136).
                if (keep == "storey")
                    foreach (var id in placements.Where(p => p.Handles(e)).SelectMany(p => p.Dependents(ctx.Model, e)).Distinct().ToList())
                        if (ctx.Model.Get(id) is { Class: IfcClass.Annotation } n && StoreyCopy.PlanStorey(ctx.Model, n) == from.Id
                            && StoreyCopy.PlanOn(ctx.Model, n.Str("viewId")!, target) is { } view)
                        {
                            var na = n.CloneAttrs();
                            na["viewId"] = view;
                            ctx.Replace(n.With(attrs: na));
                        }
                if (Rehomed(ctx, e, from, target, keep) is { } attrs) ctx.Replace(e.With(attrs: attrs));
                // A mesh's body (an OBJ's, a GLB's: not an IFC file's reference) lies in world coordinates: kept with the storey, it
                // rises with the level as the rest do (decision 4284); an IFC reference stays where the file put it.
                else if (keep == "storey" && StoredBodies.Has(e) && !StoredBodies.FromBimFile(e) && target.Num("elevation") - from.Num("elevation") is var dz && dz != 0)
                    ctx.Services.All<IElementRise>().FirstOrDefault(x => x.Handles(e))?.Lift(ctx, e, dz);
                Spatial.Contain(ctx, target.Id, e.Id);
                moved.Add((JsonNode)e.Id);
            }
            // Joins only hold on one storey.
            var set = all.Select(e => e.Id).ToHashSet();
            foreach (var rel in ctx.Model.Relations.Where(x => x.Class == Joins.Class && (set.Contains(x.Relating) != x.Related.Any(set.Contains))).ToList())
                ctx.RemoveRelation(rel.Id);
            return moved;
        }
    }

    /// <summary>
    /// The attributes an element takes on <paramref name="target"/> from <paramref name="from"/>: kept with the storey, its
    /// heights stay (a datum follows the level); kept in place (world), they make up the difference. Null: they stay as they are.
    /// </summary>
    public static JsonObject? Rehomed(ICommandContext ctx, Entity e, Entity from, Entity target, string keep)
    {
        if (keep == "world")
        {
            var attrs = e.CloneAttrs();
            var changed = false;
            foreach (var (key, fromTop) in ctx.Services.All<IStoreyLevels>().SelectMany(l => l.LevelsOf(e)).Distinct())
            {
                double Ref(Entity s) => s.Num("elevation") + (fromTop ? s.Num("height", 3) : 0);
                attrs[key] = e.Num(key) + Ref(from) - Ref(target);
                changed = true;
            }
            return changed ? attrs : null;
        }
        // Kept with the storey: what holds a height in the world goes with it.
        foreach (var s in ctx.Services.All<IStoreyShift>())
            if (s.Shifted(ctx.Model, e, target.Num("elevation") - from.Num("elevation")) is { } shifted) return shifted;
        if (ctx.Services.All<IStoreyDatum>().SelectMany(d => d.DatumsOf(e)).Distinct().ToList() is { Count: > 0 } datums)
        {
            var attrs = e.CloneAttrs();
            foreach (var key in datums) attrs[key] = e.Num(key) + from.Num("elevation") - target.Num("elevation");
            return attrs;
        }
        return null;
    }

    /// <summary>The wall a door or window fills an opening of (null: it stands on its own).</summary>
    public static Entity? Host(IModelView m, Entity e) =>
        m.RelatingOf(e.Id, IfcClass.RelFillsElement) is { } opening ? m.RelatingOf(opening.Id, IfcClass.RelVoidsElement) : null;
}
