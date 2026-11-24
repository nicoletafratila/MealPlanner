using AutoMapper;
using Common.Data.Entities;
using Common.Models;

namespace Common.Data.Profiles
{
    public class JobProfile : Profile
    {
        public JobProfile()
        {
            CreateMap<Job, JobModel>()
                .IgnoreBaseModelMembers()
                .ForMember(
                    model => model.PercentComplete,
                    opt => opt.MapFrom(data => data.TotalCount <= 0 ? 0 : (int)(data.ProcessedCount * 100.0 / data.TotalCount)));
        }
    }
}
