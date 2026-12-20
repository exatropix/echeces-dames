using System;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Échecs et Dames")]
[assembly: System.Reflection.AssemblyProduct("Échecs et Dames")]
[assembly: System.Reflection.AssemblyCompany("Exatropic")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]

namespace EchecsDames
{
    static class Programme
    {
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Fenetre());
        }
    }
}
