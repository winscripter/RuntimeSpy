// Every filename gets the part leading to an underscore
//   Add_16x.png -> Add.png

string[] dirs = Directory.GetDirectories("Images");
foreach (string dir in dirs)
{
    string[] files = Directory.GetFiles(dir);
    HashSet<string> destinations = new(StringComparer.OrdinalIgnoreCase);

    foreach (string file in files)
    {
        string filename = Path.GetFileName(file);
        string normalized = filename.Contains('_')
            ? filename.Split('_')[0] + Path.GetExtension(file)
            : filename;

        string destination = Path.Combine(dir, normalized);

        if (!destinations.Add(normalized)) // Another file already maps to this filename.
        {
            File.Delete(file);
            continue;
        }

        if (file != destination && File.Exists(destination)) // Don't overwrite an existing file.
        {
            File.Delete(file);
            continue;
        }

        if (file != destination)
            File.Move(file, destination);
    }
}
