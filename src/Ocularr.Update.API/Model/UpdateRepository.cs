using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Ocularr.Update.API.Datastore;

namespace Ocularr.Update.API.Model
{
    public interface IUpdateRepository : IBasicRepository<UpdateEntity>
    {
        Task<UpdateEntity> Find(string version, string branch);
        Task<List<UpdateEntity>> FindByBranch(string branch);
    }

    public class UpdateRepository : BasicRepository<UpdateEntity>, IUpdateRepository
    {
        public UpdateRepository(IDatabase database)
        : base(database)
        {
        }

        public async Task<UpdateEntity> Find(string version, string branch)
        {
            var result = await Query(x => x.Version == version && x.Branch == branch)
                .ConfigureAwait(false);
            return result.SingleOrDefault();
        }

        public Task<List<UpdateEntity>> FindByBranch(string branch)
        {
            return Query(x => x.Branch == branch);
        }
    }
}
