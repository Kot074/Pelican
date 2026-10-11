using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Pelican.VectorMySQLProxy.Models;

[Table("jos_modules")]
public partial class JosModule
{
    [Column("id")]
    public int Id { get; set; }

    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("content")]
    public string Content { get; set; } = string.Empty;

    [Column("ordering")]
    public int Ordering { get; set; }

    [Column("position")]
    [StringLength(50)]
    public string Position { get; set; } = string.Empty;

    [Column("published")]
    public sbyte Published { get; set; }

    [Column("module")]
    [StringLength(50)]
    public string Module { get; set; } = string.Empty;

    [Column("numnews")]
    public int Numnews { get; set; }

    [Column("access")]
    public byte Access { get; set; }

    [Column("showtitle")]
    public byte Showtitle { get; set; }

    [Column("params")]
    public string Params { get; set; } = string.Empty;

    [Column("iscore")]
    public sbyte Iscore { get; set; }

    [Column("client_id")]
    public sbyte ClientId { get; set; }

    [Column("control")]
    public string Control { get; set; } = string.Empty;
}
