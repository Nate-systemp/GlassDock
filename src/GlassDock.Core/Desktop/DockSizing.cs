namespace GlassDock.Core.Desktop;

public enum PinnedDockPlacement { BottomAttached, Floating }

public readonly record struct DockSizing(double Scale, PinnedDockPlacement Placement, double FloatingGap)
{
    public double Height => 68 * Scale;
    public double Radius => 34 * Scale;
    public double ClipDepth => Placement == PinnedDockPlacement.BottomAttached ? Radius : 0;
    public double Gap => Placement == PinnedDockPlacement.Floating ? FloatingGap * Scale : 0;
    public double SurfaceBottom => Gap - ClipDepth;
    public double SurfaceHeight => Height + ClipDepth;
    public double Clearance => 8 * Scale;
    public double ReservedHeight => Height + Gap + Clearance;
    public static int AdditionalReservationPixels(double heightDips, double dpiScale, int existingBottomPixels) =>
        Math.Max(1, (int)Math.Ceiling(heightDips * dpiScale) - Math.Max(0, existingBottomPixels));
}
