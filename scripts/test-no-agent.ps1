# Тесты группы NoAgent: не запускают локальный агент.
dotnet test tests\GostCheck.Tests\GostCheck.Tests.csproj --filter "Group=NoAgent" --nologo
