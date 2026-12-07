// NOTE: The complete role-selectable Host/Client UI implementation is in the first import milestone.
// This entry point intentionally remains minimal until the full source is copied into this repository.
using System.Windows.Forms;
namespace FreedomRemoteAssistant;
internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        MessageBox.Show("Freedom Remote Assistant — initial repository import. Host/Client UI source is being migrated.", "FRA");
    }
}
