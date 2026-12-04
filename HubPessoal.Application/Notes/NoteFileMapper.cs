using HubPessoal.Domain.Entities;

namespace HubPessoal.Application.Notes;

public record MaterializedFile(string Path, string Content);

public record FileLayout(
    IReadOnlyDictionary<Guid, string> FolderSegments,
    IReadOnlyDictionary<Guid, string> NoteStems);

public static class NoteFileMapper
{
    public const string NotesRoot = "notes";
    public const string KeepFileName = ".gitkeep";

    private static readonly char[] InvalidCharacters = { '/', '\\', ':', '*', '?', '"', '<', '>', '|' };

    public static List<MaterializedFile> Materialize(List<Note> notes, List<NoteFolder> folders)
    {
        var foldersById = folders.ToDictionary(f => f.Id);
        var files = new List<MaterializedFile>();
        var layout = Layout(notes, folders);

        foreach (var note in notes)
        {
            var directory = DirectoryFor(note.FolderId, foldersById, layout.FolderSegments);
            var path = Join(directory, $"{layout.NoteStems[note.Id]}.md");
            var content = NoteFileFormat.Serialize(
                note.Id, note.Tags, note.IsPinned, note.CreatedAt, note.Content);

            files.Add(new MaterializedFile(path, content));
        }

        var directoriesWithNotes = files
            .Select(f => f.Path[..f.Path.LastIndexOf('/')])
            .ToHashSet();

        foreach (var directory in AllDirectories(folders, foldersById, layout.FolderSegments))
        {
            if (!directoriesWithNotes.Contains(directory))
            {
                files.Add(new MaterializedFile(Join(directory, KeepFileName), string.Empty));
            }
        }

        return files;
    }

    public static FileLayout Layout(List<Note> notes, List<NoteFolder> folders)
    {
        var foldersById = folders.ToDictionary(f => f.Id);

        var folderSegments = folders
            .GroupBy(f => f.ParentFolderId)
            .SelectMany(siblings => AssignNames(
                siblings.OrderBy(f => f.CreatedAt).ThenBy(f => f.Id).Select(f => (f.Id, Sanitize(f.Name)))))
            .ToDictionary(pair => pair.Id, pair => pair.Name);

        var noteStems = notes
            .GroupBy(n => DirectoryFor(n.FolderId, foldersById, folderSegments))
            .SelectMany(siblings => AssignNames(
                siblings.OrderBy(n => n.CreatedAt).ThenBy(n => n.Id).Select(n => (n.Id, Sanitize(n.Title)))))
            .ToDictionary(pair => pair.Id, pair => pair.Name);

        return new FileLayout(folderSegments, noteStems);
    }

    private static List<(Guid Id, string Name)> AssignNames(IEnumerable<(Guid Id, string Name)> items)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var assigned = new List<(Guid Id, string Name)>();

        foreach (var (id, name) in items)
        {
            var candidate = name;

            if (!used.Add(candidate))
            {
                candidate = $"{name} ({id.ToString("N")[..8]})";

                if (!used.Add(candidate))
                {
                    candidate = $"{name} ({id:N})";
                    used.Add(candidate);
                }
            }

            assigned.Add((id, candidate));
        }

        return assigned;
    }

    private static string DirectoryFor(
        Guid? folderId,
        IReadOnlyDictionary<Guid, NoteFolder> foldersById,
        IReadOnlyDictionary<Guid, string> folderSegments)
    {
        var segments = new List<string>();
        var current = folderId;

        while (current is not null && foldersById.TryGetValue(current.Value, out var folder))
        {
            segments.Insert(0, folderSegments.TryGetValue(folder.Id, out var segment) ? segment : Sanitize(folder.Name));
            current = folder.ParentFolderId;
        }

        segments.Insert(0, NotesRoot);
        return string.Join('/', segments);
    }

    public static string Sanitize(string name)
    {
        var sanitized = new string(name
            .Select(c => InvalidCharacters.Contains(c) || char.IsControl(c) ? '-' : c)
            .ToArray())
            .Trim()
            .TrimEnd('.');

        return string.IsNullOrEmpty(sanitized) ? "untitled" : sanitized;
    }

    private static IEnumerable<string> AllDirectories(
        List<NoteFolder> folders,
        IReadOnlyDictionary<Guid, NoteFolder> foldersById,
        IReadOnlyDictionary<Guid, string> folderSegments)
    {
        yield return NotesRoot;

        foreach (var folder in folders)
        {
            yield return DirectoryFor(folder.Id, foldersById, folderSegments);
        }
    }

    private static string Join(string directory, string fileName) => $"{directory}/{fileName}";
}
