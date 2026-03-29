using SourceCode.Services.HttpListener;

try
{
    List<Task> tasks = new List<Task>()
    {
        HttpListenerAppService.Run(),
    };
    await Task.WhenAny(tasks);
}
catch
{
}

await Task.Delay(-1);