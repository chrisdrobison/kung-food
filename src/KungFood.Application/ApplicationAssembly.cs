using System.Reflection;

namespace KungFood.Application;

public static class ApplicationAssembly
{
    public static Assembly Value => typeof(ApplicationAssembly).Assembly;
}
