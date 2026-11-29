namespace GostCheck.Diagnostics.Checks;

public sealed class Check11_Port9443 : EndpointCheckBase
{
    public override string Host => "corporate.psbank.ru";
    public override int Port => 9443;
    public override int Number => 11;
    public override string DisplayName => "Порт 9443";
}
