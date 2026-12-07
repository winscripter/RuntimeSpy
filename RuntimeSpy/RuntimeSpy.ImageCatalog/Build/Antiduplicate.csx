// Removes duplicate file extensions (e.g. two BMP files) per icon
// and removes underscores from Filenames
string[] dirs = Directory.GetDirectories("Images");
int numFilt = 0;
foreach (string dir in dirs)
{
    string[] files = Directory.GetFiles(dir);
    HashSet<string> extensions = new();
    HashSet<string> fixedFiles = new();
    int numTotal = 0;
    if (files.Any(x => x.Contains("_")))
    {
        foreach (string file in files)
        {
            if (!extensions.Contains(Path.GetExtension(file)))
            {
                extensions.Add(Path.GetExtension(file));
                fixedFiles.Add(file);
            }
        }
    }
    //IEnumerable<string> removeUnderscore = fixedFiles.Select(x => x.Split('_')[0] + Path.GetExtension(x)).Distinct();
    foreach (string file in files.Except(fixedFiles))
    {
        Console.WriteLine("Filtering: " + file);
        File.Delete(file);
        numFilt++;
    }
}
Console.WriteLine("Filtered " + numFilt + " files");
