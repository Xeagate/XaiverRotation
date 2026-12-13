// Minimal Dalamud persistence host stubs for linking the real Configuration type in offline tests.
namespace Dalamud.Configuration
{
    public interface IPluginConfiguration
    {
        int Version { get; set; }
    }
}

namespace Xaiver.Dalamud
{
    internal static class Plugin
    {
        internal static readonly TestPluginInterface PluginInterface = new();

        internal sealed class TestPluginInterface
        {
            public void SavePluginConfig(object configuration) { }
        }
    }
}
