using System;
using System.Collections.Generic;

namespace FourShadows.Core
{
    // Command-line flags for QA runs (brief 7.3 "QA hooks"):
    //   -qa-scenario <name>   run a scripted scenario (see QaDirector)
    //   -qa-seed <n>          fix the squad shuffle seed
    //   -qa-order Sword,Smoke,Guns,Giant   force the squad order
    //   -qa-capture           take screenshots during the scenario
    //   -qa-god               the active ninja takes no damage (traversal and boss scenarios)
    // Tests can set Override to simulate a command line.
    public static class QaArgs
    {
        public static string[] Override;

        static string[] Args => Override ?? Environment.GetCommandLineArgs();

        public static string Value(string flag)
        {
            var args = Args;
            for (int i = 0; i < args.Length - 1; i++)
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            return null;
        }

        public static bool Has(string flag)
        {
            foreach (var a in Args)
                if (string.Equals(a, flag, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static string Scenario => Value("-qa-scenario");
        public static bool Capture => Has("-qa-capture");
        public static bool God => Has("-qa-god");

        public static int? Seed
        {
            get
            {
                string v = Value("-qa-seed");
                return int.TryParse(v, out int seed) ? seed : (int?)null;
            }
        }

        // Ninja ids in the forced order, lower case, or null when the flag is absent.
        public static List<string> Order
        {
            get
            {
                string v = Value("-qa-order");
                if (string.IsNullOrEmpty(v)) return null;
                var list = new List<string>();
                foreach (var part in v.Split(','))
                {
                    string id = part.Trim().ToLowerInvariant();
                    if (id.Length > 0) list.Add(id);
                }
                return list;
            }
        }
    }
}
