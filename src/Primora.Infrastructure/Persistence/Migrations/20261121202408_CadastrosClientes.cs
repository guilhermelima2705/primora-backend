using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Primora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CadastrosClientes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cadastros_clientes",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    unidade_versao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unidade_id = table.Column<string>(type: "text", nullable: false),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    telefone = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    versao_edicao = table.Column<Guid>(type: "uuid", nullable: false),
                    historico_versao_id = table.Column<Guid>(type: "uuid", nullable: true),
                    historico_unidade_id = table.Column<string>(type: "text", nullable: true),
                    historico_cliente_id = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cadastros_clientes", x => x.id);
                    table.CheckConstraint("ck_cadastros_datas", "atualizado_em >= criado_em");
                    table.CheckConstraint("ck_cadastros_historico", "(historico_versao_id IS NULL AND historico_unidade_id IS NULL AND historico_cliente_id IS NULL)\nOR (historico_versao_id IS NOT NULL AND historico_unidade_id IS NOT NULL AND historico_cliente_id IS NOT NULL)");
                    table.CheckConstraint("ck_cadastros_nome", "length(btrim(nome)) BETWEEN 1 AND 200");
                    table.ForeignKey(
                        name: "fk_cadastros_historico",
                        columns: x => new { x.historico_versao_id, x.historico_unidade_id, x.historico_cliente_id },
                        principalSchema: "public",
                        principalTable: "clientes",
                        principalColumns: new[] { "versao_id", "unidade_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cadastros_unidade",
                        columns: x => new { x.unidade_versao_id, x.unidade_id },
                        principalSchema: "public",
                        principalTable: "unidades",
                        principalColumns: new[] { "versao_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_cadastros_unidade_status",
                schema: "public",
                table: "cadastros_clientes",
                columns: new[] { "unidade_versao_id", "unidade_id", "ativo" });

            migrationBuilder.CreateIndex(
                name: "ux_cadastros_historico",
                schema: "public",
                table: "cadastros_clientes",
                columns: new[] { "historico_versao_id", "historico_unidade_id", "historico_cliente_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cadastros_clientes",
                schema: "public");
        }
    }
}
