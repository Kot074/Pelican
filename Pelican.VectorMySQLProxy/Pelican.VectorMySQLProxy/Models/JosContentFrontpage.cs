using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Pelican.VectorMySQLProxy.Models;

/// <summary>
/// Модель для таблицы jos_content_frontpage
/// Отображение контента на главной странице
/// </summary>
public class JosContentFrontpage
{
    [Key]
    [Column("content_id")]
    public int ContentId { get; set; }

    [Column("ordering")]
    public int Ordering { get; set; }
}
