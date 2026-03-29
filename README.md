dotnet publish "AISmartTrading.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "D:\Deployed\AITrader"

dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "D:\Output"