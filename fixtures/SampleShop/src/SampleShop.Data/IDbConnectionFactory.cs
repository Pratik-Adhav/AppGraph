using System.Data;

namespace SampleShop.Data;

public interface IDbConnectionFactory
{
    IDbConnection Create();
}
