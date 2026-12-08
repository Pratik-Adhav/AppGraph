namespace SampleShop.Api.Endpoints;

public static class HealthEndpoints
{
    public static IResult GetHealth() => Results.Ok(new { status = "ok" });
}
