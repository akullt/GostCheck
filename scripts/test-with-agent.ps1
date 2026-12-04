# Тесты группы Agent: поднимают локальный агент (Kestrel на loopback) и проверяют API.
dotnet test tests\GostCheck.Tests\GostCheck.Tests.csproj --filter "Group=Agent" --nologo
