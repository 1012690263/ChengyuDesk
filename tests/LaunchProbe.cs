using System;
using System.IO;
class LaunchProbe
{
    [STAThread]
    static void Main()
    {
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"probe-result.txt"),"OK");
    }
}
