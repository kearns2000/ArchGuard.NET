namespace ArchGuard.Cli;

internal sealed class CliArguments
{
    public string Command { get; init; } = "scan";
    public string? Subcommand { get; init; }
    public bool Help { get; init; }
    public bool Version { get; init; }
    public string? ConfigPath { get; init; }
    public string? BaselinePath { get; init; }
    public string? HtmlPath { get; init; }
    public string? MermaidPath { get; init; }
    public string? Preset { get; init; }
    public string? Root { get; init; }
    public string? Framework { get; init; }
    public string? Configuration { get; init; }
    public bool GitHub { get; init; }
    public bool Confirm { get; init; }
    public IReadOnlyList<string> Inputs { get; init; } = [];
    public IReadOnlyList<string> Includes { get; init; } = [];
    public IReadOnlyList<string> Excludes { get; init; } = [];

    public static CliArguments Parse(string[] args)
    {
        if (args.Length == 0)
        {
            return new CliArguments { Command = "scan" };
        }

        var help = false;
        var version = false;
        string? command = null;
        string? subcommand = null;
        string? config = null;
        string? baseline = null;
        string? html = null;
        string? mermaid = null;
        string? preset = null;
        string? root = null;
        string? framework = null;
        string? configuration = null;
        var github = false;
        var confirm = false;
        var inputs = new List<string>();
        var includes = new List<string>();
        var excludes = new List<string>();

        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help" or "-h":
                    help = true;
                    break;
                case "--version":
                    version = true;
                    break;
                case "--config":
                    config = ReadValue(args, ref i, arg);
                    break;
                case "--baseline":
                    baseline = ReadValue(args, ref i, arg);
                    break;
                case "--html":
                    html = ReadValue(args, ref i, arg);
                    break;
                case "--mermaid":
                    mermaid = ReadValue(args, ref i, arg);
                    break;
                case "--preset":
                    preset = ReadValue(args, ref i, arg);
                    break;
                case "--root":
                    root = ReadValue(args, ref i, arg);
                    break;
                case "--framework":
                    framework = ReadValue(args, ref i, arg);
                    break;
                case "--configuration":
                    configuration = ReadValue(args, ref i, arg);
                    break;
                case "--input":
                    inputs.Add(ReadValue(args, ref i, arg));
                    break;
                case "--include":
                    includes.Add(ReadValue(args, ref i, arg));
                    break;
                case "--exclude":
                    excludes.Add(ReadValue(args, ref i, arg));
                    break;
                case "--github":
                    github = true;
                    break;
                case "--confirm":
                    confirm = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                    {
                        throw new CliException($"Unknown option '{arg}'. Run archguard-net --help.");
                    }

                    if (command is null)
                    {
                        command = arg;
                    }
                    else if (subcommand is null && command == "baseline")
                    {
                        subcommand = arg;
                    }
                    else
                    {
                        throw new CliException($"Unexpected argument '{arg}'. Run archguard-net --help.");
                    }

                    break;
            }
        }

        return new CliArguments
        {
            Command = command ?? "scan",
            Subcommand = subcommand,
            Help = help,
            Version = version,
            ConfigPath = config,
            BaselinePath = baseline,
            HtmlPath = html,
            MermaidPath = mermaid,
            Preset = preset,
            Root = root,
            Framework = framework,
            Configuration = configuration,
            GitHub = github,
            Confirm = confirm,
            Inputs = inputs,
            Includes = includes,
            Excludes = excludes
        };
    }

    private static string ReadValue(string[] args, ref int index, string option)
    {
        if (index + 1 >= args.Length)
        {
            throw new CliException($"Option '{option}' requires a value.");
        }

        index++;
        return args[index];
    }
}

internal sealed class CliException : Exception
{
    public CliException(string message) : base(message)
    {
    }
}
