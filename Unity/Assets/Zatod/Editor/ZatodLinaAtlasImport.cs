namespace Zatod.Editor
{
    // Compatibility entry point for the verified Lina pilot.
    public static class ZatodLinaAtlasImport
    {
        public static void Apply()=>ZatodAtlasImport.ApplyResources(new[]{"Lina"});
    }
}
