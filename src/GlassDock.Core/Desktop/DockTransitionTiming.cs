namespace GlassDock.Core.Desktop;

public static class DockTransitionTiming
{
    public static double Duration(bool expanded, double progress) =>
        Math.Clamp((expanded ? 380 : 300) * Math.Abs((expanded ? 1 : 0) - progress),
            45, expanded ? 380 : 300);
}
