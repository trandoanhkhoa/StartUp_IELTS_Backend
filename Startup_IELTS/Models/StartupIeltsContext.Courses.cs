using Microsoft.EntityFrameworkCore;

namespace Startup_IELTS.Models;

public partial class StartupIeltsContext
{
    public DbSet<CourseTemplate> CourseTemplates => Set<CourseTemplate>();
    public DbSet<ClassCourse> ClassCourses => Set<ClassCourse>();
    public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();
    public DbSet<ClassCourseProgress> ClassCourseProgress => Set<ClassCourseProgress>();
}
