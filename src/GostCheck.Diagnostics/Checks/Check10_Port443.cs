namespace GostCheck.Diagnostics.Checks;

public sealed class Check10_Port443 : EndpointCheckBase
{
    public override string Host => "corporate.psbank.ru";
    public override int Port => 443;
    public override int Number => 10;
    public override string DisplayName => "Порт 443";
}
