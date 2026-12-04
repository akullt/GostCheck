# Тесты группы NoAgent: не запускают локальный агент (ядро, страница, конфигурация).
dotnet test tests\GostCheck.Tests\GostCheck.Tests.csproj --filter "Group=NoAgent" --nologo
