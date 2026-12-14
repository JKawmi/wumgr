using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Reads or writes a whole INI file at once. The Windows profile functions open and parse the file
// on every single value, which gets very slow for files with many sections.
class IniFile
{
    // section names and keys are case insensitive, like with the Windows functions; section order is kept
    private List<string> mOrder = new List<string>();
    private Dictionary<string, Dictionary<string, string>> mSections = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

    public static IniFile Load(string path)
    {
        if (!File.Exists(path))
            return new IniFile();
        try
        {
            return Parse(File.ReadAllBytes(path));
        }
        catch (Exception err)
        {
            AppLog.Line("Can't read {0}: {1}", path, err.Message);
            return new IniFile();
        }
    }

    // an INI file from memory, e.g. one embedded in the exe
    public static IniFile Load(Stream stream)
    {
        if (stream == null)
            return new IniFile();
        using (MemoryStream mem = new MemoryStream())
        {
            stream.CopyTo(mem);
            return Parse(mem.ToArray());
        }
    }

    private static IniFile Parse(byte[] bytes)
    {
        IniFile ini = new IniFile();
        string text;
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            text = Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            text = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        else
            text = Encoding.Default.GetString(bytes); // ANSI, as written by the Windows functions to a new file

        Dictionary<string, string> section = null;
        foreach (string raw in text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == ';')
                continue;

            if (line[0] == '[' && line[line.Length - 1] == ']')
            {
                section = ini.GetSection(line.Substring(1, line.Length - 2).Trim(), true);
                continue;
            }

            int pos = line.IndexOf('=');
            if (section == null || pos <= 0)
                continue;

            string key = line.Substring(0, pos).Trim();
            string value = line.Substring(pos + 1).Trim();
            // the Windows functions strip one pair of surrounding quotes
            if (value.Length >= 2 && ((value[0] == '"' && value[value.Length - 1] == '"') || (value[0] == '\'' && value[value.Length - 1] == '\'')))
                value = value.Substring(1, value.Length - 2);
            // like the Windows functions, the first occurrence of a key counts
            if (!section.ContainsKey(key))
                section[key] = value;
        }
        return ini;
    }

    private Dictionary<string, string> GetSection(string name, bool create)
    {
        Dictionary<string, string> section;
        if (!mSections.TryGetValue(name, out section) && create)
        {
            section = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            mSections[name] = section;
            mOrder.Add(name);
        }
        return section;
    }

    public IEnumerable<string> Sections { get { return mOrder; } }

    public bool HasSection(string section) { return mSections.ContainsKey(section); }

    public string Get(string section, string key, string def = "")
    {
        Dictionary<string, string> values = GetSection(section, false);
        string value;
        if (values == null || !values.TryGetValue(key, out value))
            return def;
        return value;
    }

    public void Set(string section, string key, string value)
    {
        // a value can not span lines in an INI file
        GetSection(section, true)[key] = (value ?? "").Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
    }

    // UTF-16, the encoding the Windows functions read without losing characters; replaced in one step so a reader never sees half a file
    public void Save(string path)
    {
        StringBuilder text = new StringBuilder();
        foreach (string name in mOrder)
        {
            text.Append('[').Append(name).Append("]\r\n");
            foreach (KeyValuePair<string, string> value in mSections[name])
                text.Append(value.Key).Append('=').Append(value.Value).Append("\r\n");
            text.Append("\r\n");
        }

        // the folder may not exist yet, the Windows functions did not create it either but failed silently
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string temp = path + ".tmp";
        File.WriteAllText(temp, text.ToString(), new UnicodeEncoding(false, true));
        if (File.Exists(path))
            File.Replace(temp, path, null);
        else
            File.Move(temp, path);
    }
}
