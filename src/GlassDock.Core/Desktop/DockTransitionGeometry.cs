namespace GlassDock.Core.Desktop;

public static class DockTransitionGeometry
{
    public const double CollapsedWidth = 180;
    public const double CollapsedHeight = 5;

    public static double SlideBottom(double progress, double expandedHeight, double expandedBottom) =>
        -expandedHeight + (expandedHeight + expandedBottom) * Math.Clamp(progress, 0, 1);
}
