# Тесты группы Agent: поднимают локальный агент (Kestrel на loopback).
dotnet test tests\GostCheck.Tests\GostCheck.Tests.csproj --filter "Group=Agent" --nologo
