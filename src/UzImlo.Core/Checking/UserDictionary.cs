using UzImlo.Core.Text;

namespace UzImlo.Core.Checking;

/// <summary>
/// Personal dictionary (F-08): words the user accepts. Stored as canonical, case-folded strings;
/// a word added in one script is matched in that script (cross-script forms are added by the
/// caller through the transliterator). Thread-safe for concurrent reads and writes.
/// </summary>
public sealed class UserDictionary
{
    private readonly object _gate = new();
    private HashSet<string> _words = new(StringComparer.Ordinal);

    /// <summary>Raised after the word set changes.</summary>
    public event EventHandler? Changed;

    /// <summary>Number of words.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _words.Count;
            }
        }
    }

    /// <summary>Adds a word; returns false if it was already present.</summary>
    public bool Add(string word)
    {
        string key = Key(word);
        if (key.Length == 0)
        {
            return false;
        }

        bool added;
        lock (_gate)
        {
            var copy = new HashSet<string>(_words, StringComparer.Ordinal);
            added = copy.Add(key);
            if (added)
            {
                _words = copy;
            }
        }

        if (added)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return added;
    }

    /// <summary>Removes a word; returns false if it was not present.</summary>
    public bool Remove(string word)
    {
        string key = Key(word);
        bool removed;
        lock (_gate)
        {
            var copy = new HashSet<string>(_words, StringComparer.Ordinal);
            removed = copy.Remove(key);
            if (removed)
            {
                _words = copy;
            }
        }

        if (removed)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }

        return removed;
    }

    /// <summary>True if the word (any capitalisation, any apostrophe variant) is in the dictionary.</summary>
    public bool Contains(ReadOnlySpan<char> word)
    {
        var snapshot = _words; // immutable snapshot (copy-on-write)
        return snapshot.Count > 0 && snapshot.Contains(Key(word));
    }

    /// <summary>All words, sorted.</summary>
    public IReadOnlyList<string> Words
    {
        get
        {
            var list = _words.ToList();
            list.Sort(StringComparer.Ordinal);
            return list;
        }
    }

    /// <summary>Replaces the content with <paramref name="words"/>.</summary>
    public void ReplaceAll(IEnumerable<string> words)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        foreach (string w in words)
        {
            string key = Key(w);
            if (key.Length > 0)
            {
                set.Add(key);
            }
        }

        lock (_gate)
        {
            _words = set;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Loads words from a UTF-8 file: one word per line, '#' starts a comment.</summary>
    public void Load(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        ReplaceAll(File.ReadLines(path)
            .Select(l => l.Split('#', 2)[0].Trim())
            .Where(l => l.Length > 0));
    }

    /// <summary>Saves the words as UTF-8 text, one per line.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllLines(path, Words, new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string Key(ReadOnlySpan<char> word) => WordNormalizer.Normalize(word.Trim()).ToLowerInvariant();
}
