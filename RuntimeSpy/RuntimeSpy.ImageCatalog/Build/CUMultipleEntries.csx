// Cleanup multiple files in one folder
string[] dirs = Directory.GetDirectories("Images");
foreach (string dir in dirs)
{
    string[] files = Directory.GetFiles(dir);
    if (files.Any(x => x.Contains("_")))
    {
        Console.WriteLine($"Multiple entries found in {dir}");
    }
}
