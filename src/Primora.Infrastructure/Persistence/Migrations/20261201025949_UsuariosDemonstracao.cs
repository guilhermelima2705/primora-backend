using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Primora.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class UsuariosDemonstracao : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuarios",
                schema: "public",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    nome_normalizado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    senha_hash = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    perfil = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "usuario_unidades",
                schema: "public",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    versao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    unidade_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuario_unidades", x => new { x.usuario_id, x.versao_id, x.unidade_id });
                    table.ForeignKey(
                        name: "FK_usuario_unidades_unidades_versao_id_unidade_id",
                        columns: x => new { x.versao_id, x.unidade_id },
                        principalSchema: "public",
                        principalTable: "unidades",
                        principalColumns: new[] { "versao_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_usuario_unidades_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "public",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_usuario_unidades_versao_id_unidade_id",
                schema: "public",
                table: "usuario_unidades",
                columns: new[] { "versao_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "IX_usuarios_nome_normalizado",
                schema: "public",
                table: "usuarios",
                column: "nome_normalizado",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "usuario_unidades",
                schema: "public");

            migrationBuilder.DropTable(
                name: "usuarios",
                schema: "public");
        }
    }
}
