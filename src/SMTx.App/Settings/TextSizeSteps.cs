namespace SMTx.App.Settings;

/// <summary>The available text sizes.</summary>
public static class TextSizeSteps
{
    public static IReadOnlyList<float> All { get; } = [AppSettings.SmallestText, 0.9f, 1, 1.1f, 1.25f, 1.5f, 1.75f, AppSettings.LargestText];

    /// <summary>The next larger or smaller step, or the same size if there are no more.</summary>
    public static float Next(float size, bool larger) => larger
        ? All.Where(step => step > size + 0.01f).DefaultIfEmpty(size).Min()
        : All.Where(step => step < size - 0.01f).DefaultIfEmpty(size).Max();
}
