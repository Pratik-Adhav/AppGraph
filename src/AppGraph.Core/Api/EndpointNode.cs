namespace AppGraph.Core.Api;

/// <summary>An HTTP endpoint.</summary>
/// <param name="Id"><c>"{HttpMethod} {Route}"</c>, e.g. <c>GET /api/Products/{id:int}</c>.</param>
/// <param name="HttpMethod">Upper-case verb, or <c>ANY</c> when the endpoint accepts every method.</param>
/// <param name="Route">Route template with a leading '/', tokens replaced, parameters and constraints kept as written.</param>
public sealed record EndpointNode(string Id, string HttpMethod, string Route);
