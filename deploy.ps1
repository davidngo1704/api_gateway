dotnet publish -c Release -r linux-x64 --self-contained true -p:PublishTrimmed=false -p:PublishSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o publish

