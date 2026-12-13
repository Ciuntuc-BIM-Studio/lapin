using Lapin.Model;

namespace Lapin.Mep;

/// <summary>The electrical calculation on the network (docs/plan-mep.md E2): loads, circuits, currents and voltage drop, worked out on every ask.</summary>
public static partial class ElectricalCalc
{
    /// <summary>
    /// A node's connected load, W: a box's is its devices'; a device's its own duty, else its type's power, else its role's duty
    /// when the role's duty is in watts; 0 for what draws nothing (a switch, a rise).
    /// </summary>
    public static double Load(IModelView m, Entity n)
    {
        if (Frames.IsFrame(n)) return Frames.DevicesIn(m, n).Sum(d => Load(m, d));
        if (Nodes.RoleOf(n) is not { } role || role.IsSource) return 0;
        if (DeviceTypes.Power(m, n) is { } p) return Math.Max(0, p);
        return role.DutyUnit == "W" ? Math.Max(0, role.Duty) : 0;
    }
}
