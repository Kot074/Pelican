using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Pelican.VectorMySQLProxy.Models;

[Table("jos_content")]
public partial class JosContent
{
    [Column("id")]
    public int Id { get; set; }

    [Column("title")]
    [StringLength(255)]
    public string Title { get; set; } = string.Empty;

    [Column("alias")]
    [StringLength(255)]
    public string Alias { get; set; } = string.Empty;

    [Column("title_alias")]
    [StringLength(255)]
    public string TitleAlias { get; set; } = string.Empty;

    [Column("introtext")]
    public string Introtext { get; set; } = string.Empty;

    [Column("fulltext")]
    public string Fulltext { get; set; } = string.Empty;

    [Column("state")]
    public sbyte State { get; set; }

    [Column("sectionid")]
    public int SectionId { get; set; }

    [Column("mask")]
    public int Mask { get; set; }

    [Column("catid")]
    public int CatId { get; set; }

    [Column("created")]
    public DateTime Created { get; set; }

    [Column("created_by")]
    public int CreatedBy { get; set; }

    [Column("created_by_alias")]
    [StringLength(255)]
    public string CreatedByAlias { get; set; } = string.Empty;

    [Column("modified")]
    public DateTime Modified { get; set; }

    [Column("modified_by")]
    public int ModifiedBy { get; set; }

    [Column("checked_out")]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int CheckedOut { get; set; }

    [Column("checked_out_time")]
    public DateTime CheckedOutTime { get; set; }

    [Column("publish_up")]
    public DateTime PublishUp { get; set; }

    [Column("publish_down")]
    public DateTime PublishDown { get; set; }

    [Column("images")]
    public string Images { get; set; } = string.Empty;

    [Column("urls")]
    public string Urls { get; set; } = string.Empty;

    [Column("attribs")]
    public string Attribs { get; set; } = string.Empty;

    [Column("version")]
    public int Version { get; set; }

    [Column("parentid")]
    public int ParentId { get; set; }

    [Column("ordering")]
    public int Ordering { get; set; }

    [Column("metakey")]
    public string MetaKey { get; set; } = string.Empty;

    [Column("metadesc")]
    public string MetaDesc { get; set; } = string.Empty;

    [Column("access")]
    public int Access { get; set; }

    [Column("hits")]
    public int Hits { get; set; }

    [Column("metadata")]
    public string Metadata { get; set; } = string.Empty;
}
