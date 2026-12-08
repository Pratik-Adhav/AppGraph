namespace SampleShop.Data;

public abstract class RepositoryBase
{
    protected RepositoryBase(IDbConnectionFactory connections) => Connections = connections;

    protected IDbConnectionFactory Connections { get; }
}
