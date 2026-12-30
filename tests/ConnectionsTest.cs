using System;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Chengyu
{
    internal static class ConnectionsTest
    {
        [STAThread]
        static void Main()
        {
            Console.WriteLine(Connections.Read());
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 10; i++)
            {
                var sample = Task.Run(() => Connections.Read()).Result;
                var type = sample.GetType();
                int volume = (int)type.GetProperty("volume").GetValue(sample);
                int speed = (int)type.GetProperty("speed").GetValue(sample);
                if (volume < -1 || volume > 100 || speed < -1) throw new Exception("Invalid device reading.");
                if (i == 0) Console.WriteLine(sample);
            }
            Console.WriteLine("Mean worker read {0} ms", watch.ElapsedMilliseconds / 10.0);
        }
    }
}
