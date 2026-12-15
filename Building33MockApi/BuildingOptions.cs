namespace Building33MockApi;

public sealed class BuildingOptions
{
    public BuildingOptions(string number)
    {
        Number = number;
    }

    public string Number { get; }

    public string KeyPrefix => $"building:{Number}:";

    public string Urls => Number switch
    {
        "31" => "http://127.0.0.1:15131;https://127.0.0.1:17131",
        "32" => "http://127.0.0.1:15132;https://127.0.0.1:17132",
        "33" => "http://127.0.0.1:15133;https://127.0.0.1:17133",
        _ => throw new Exception("Building:Number must be 31, 32, or 33.")
    };
}
