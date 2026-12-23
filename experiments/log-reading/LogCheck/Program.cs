using LogCheck;

// self-test          check the reading rules on invented logs, in a temporary folder
// find               list the EVE log folders on this computer
// check [folder]     compare EVE's real logs with the rules, then watch them for a minute
//                    Reads only. Prints counts, never names, systems or messages.
switch (args)
{
    case ["self-test"]:
        return SelfTest.Run() ? 0 : 1;
    case ["find"]:
        foreach (string found in LogFolders.Find())
        {
            Console.WriteLine(found);
        }

        return 0;
    case ["check", .. var rest]:
        return RealCheck.Run(rest is [string folder] ? folder : LogFolders.Find().FirstOrDefault()) ? 0 : 1;
    case ["write", string file]: // used by self-test
        return SelfTest.Write(file);
    default:
        Console.WriteLine("Use: self-test, find, or check [folder]");
        return 2;
}
