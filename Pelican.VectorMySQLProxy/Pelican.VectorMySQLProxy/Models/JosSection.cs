using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Pelican.VectorMySQLProxy.Models;

[Table("jos_sections")]
public partial class JosSection
{
    [Column("id")]
    public int Id { get; set; }

    [Column("title")]
    [StringLength(255)]
    public string Title { get; set; } = string.Empty;

    [Column("name")]
    [StringLength(255)]
    public string Name { get; set; } = string.Empty;

    [Column("alias")]
    [StringLength(255)]
    public string Alias { get; set; } = string.Empty;

    [Column("image")]
    public string Image { get; set; } = string.Empty;

    [Column("scope")]
    [StringLength(50)]
    public string Scope { get; set; } = string.Empty;

    [Column("image_position")]
    [StringLength(30)]
    public string ImagePosition { get; set; } = string.Empty;

    [Column("description")]
    public string Description { get; set; } = string.Empty;

    [Column("published")]
    public sbyte Published { get; set; }

    [Column("ordering")]
    public int Ordering { get; set; }

    [Column("access")]
    public byte Access { get; set; }

    [Column("count")]
    public int Count { get; set; }

    [Column("params")]
    public string Params { get; set; } = string.Empty;
}
