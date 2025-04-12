using System.Reflection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Config;
using NLog.Extensions.Logging;
using NLog.Layouts;
using NLog.Targets;
using NLog.Web;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace Pelican.Logger;

/// <summary>
/// Методы расширения для <see cref="IHostBuilder"/>
/// </summary>
public static class HostBuilderExtensions
{
    /// <summary>
    /// Добавляет логирование в базу данных Postgresql.
    /// </summary>
    /// <param name="hostBuilder">Расширяемый объект.</param>
    /// <param name="connectionString">Строка подключения.</param>
    /// <param name="applicationName">Название сервиса.</param>
    public static IHostBuilder UseNLogWithPostgresql(this IHostBuilder hostBuilder, 
        string connectionString,
        string applicationName)
    {   
        if (LogManager.Configuration.FindTargetByName("database") is DatabaseTarget databaseTarget)
        {
            databaseTarget.ConnectionString = new SimpleLayout(connectionString);
            
            var appNameParameter = databaseTarget.Parameters.First(x => x.Name == "@Application");
            appNameParameter.Layout = new SimpleLayout(applicationName);
            
            LogManager.ReconfigExistingLoggers();
        }

        hostBuilder.UseNLog();
        
        return hostBuilder;
    }
}