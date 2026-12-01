using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace Ocularr.Update.API.Model
{
    public interface IUpdateService
    {
        Task<UpdateEntity> Insert(UpdateEntity entity);
        Task<UpdateEntity> Find(string version, string branch);
        Task<List<UpdateEntity>> FindByBranch(string branch);
        Task Delete(UpdateEntity entity);
    }

    public class UpdateService : IUpdateService
    {
        private readonly ILogger _logger;
        private readonly IUpdateRepository _repo;
        private readonly IUpdateFileRepository _fileRepo;

        public UpdateService(IUpdateRepository repo,
                             IUpdateFileRepository fileRepo,
                             ILogger<IUpdateService> logger)
        {
            _repo = repo;
            _fileRepo = fileRepo;
            _logger = logger;
        }

        public Task<UpdateEntity> Insert(UpdateEntity entity)
        {
            return _repo.Insert(entity);
        }

        public Task<UpdateEntity> Find(string version, string branch)
        {
            return _repo.Find(version, branch);
        }

        public Task<List<UpdateEntity>> FindByBranch(string branch)
        {
            return _repo.FindByBranch(branch);
        }

        public async Task Delete(UpdateEntity entity)
        {
            await _fileRepo.DeleteByUpdate(entity.Id).ConfigureAwait(false);
            await _repo.Delete(entity).ConfigureAwait(false);
        }
    }
}
