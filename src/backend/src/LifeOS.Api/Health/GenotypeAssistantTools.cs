using System.ComponentModel;
using LifeOS.Api.Assistant;
using LifeOS.Application.Health.Contracts;
using ModelContextProtocol.Server;

namespace LifeOS.Api.Health;

/// <summary>Assistant tools for the followed genetic variants and the genotype file (ADR 0026).</summary>
[McpServerToolType]
public sealed class GenotypeAssistantTools
{
    private const string Strand = "Les génotypes sont ceux du fichier brut (brin « + », génome GRCh38) ; l'API ne les interprète pas.";

    [McpServerTool(Name = "get_genotype", ReadOnly = true, Title = "Génotype")]
    [Description("Le fichier de génotype choisi, les variants suivis (rsID, gène, nom, groupe, allèle à surveiller, génotype lu, statut " +
        "unread / not_found / no_call / found, nombre de copies de l'allèle surveillé, textes, marqueurs liés) et le génotype ApoE calculé " +
        "à partir de rs429358 et rs7412 (null = indéterminé). " + Strand + " " + HealthAssistantTools.PrivacyNote)]
    public static async Task<GenotypeDto> GetGenotype(IHttpContextAccessor accessor, GenotypeLibrary library, CancellationToken ct = default) =>
        await library.GetAsync(await AssistantRequest.HouseholdAsync(accessor), ct);

    [McpServerTool(Name = "set_genotype_file", Title = "Choisir le fichier de génotype")]
    [Description("Désigne le fichier de génotype : un fichier .txt (export brut SelfDecode) d'un document de santé (list_health_documents). " +
        "Un seul par compte ; en choisir un autre le remplace. Relit aussitôt tous les variants suivis.")]
    public static async Task<GenotypeDto> SetGenotypeFile(IHttpContextAccessor accessor, GenotypeLibrary library, Guid documentId, Guid fileId,
        CancellationToken ct = default) =>
        await library.SetSourceAsync(await AssistantRequest.HouseholdAsync(accessor), new GenotypeSourceRequest(documentId, fileId), ct);

    [McpServerTool(Name = "reread_genotype", Title = "Relire le génotype")]
    [Description("Relit tous les variants suivis dans le fichier de génotype.")]
    public static async Task<GenotypeDto> RereadGenotype(IHttpContextAccessor accessor, GenotypeLibrary library, CancellationToken ct = default) =>
        await library.RereadAsync(await AssistantRequest.HouseholdAsync(accessor), ct);

    [McpServerTool(Name = "lookup_genotypes", ReadOnly = true, Title = "Chercher des rsID dans le fichier")]
    [Description("Cherche des rsID dans le fichier de génotype, suivis ou non, sans rien enregistrer (pour proposer des variants à suivre). " +
        "500 rsID au plus ; genotype null = absent du fichier. " + Strand)]
    public static async Task<List<GenotypeLookupDto>> LookupGenotypes(IHttpContextAccessor accessor, GenotypeLibrary library,
        [Description("rsID cherchés, ex. [\"rs429358\", \"rs7412\"].")] List<string> rsids, CancellationToken ct = default) =>
        await library.LookupAsync(await AssistantRequest.HouseholdAsync(accessor), rsids, ct);

    [McpServerTool(Name = "follow_genetic_variants", Title = "Suivre des variants")]
    [Description("Ajoute un ou plusieurs variants à suivre, lus aussitôt dans le fichier de génotype. Faites d'abord valider la liste par " +
        "l'utilisateur. Vérifiez l'allèle à surveiller sur le brin « + » du GRCh38 (il peut différer de la notation du gène). Les textes sont " +
        "informatifs et ne remplacent pas l'avis d'un médecin ; une prédisposition n'est jamais un diagnostic.")]
    public static async Task<List<GeneticVariantDto>> FollowGeneticVariants(IHttpContextAccessor accessor, GenotypeLibrary library,
        [Description("Variants : rsid (obligatoire), gene, name, group (ex. « Méthylation, vitamines B »), watchAllele (A, C, G ou T), " +
            "markerIds (marqueurs liés, list_markers), about (à quoi il sert), means (ce que dit le génotype), todo (ce qu'on peut faire).")]
        List<GeneticVariantRequest> variants, CancellationToken ct = default) =>
        await library.CreateAsync(await AssistantRequest.HouseholdAsync(accessor), variants.Select(AssistantRequest.Validated).ToList(), ct);

    [McpServerTool(Name = "update_genetic_variant", Idempotent = true, Title = "Modifier un variant suivi")]
    [Description("Modifie un variant suivi ; un champ omis reste inchangé, un texte vide (\"\") l'efface, watchAllele \"\" retire l'allèle surveillé.")]
    public static async Task<GeneticVariantDto> UpdateGeneticVariant(IHttpContextAccessor accessor, GenotypeLibrary library, Guid variantId,
        string? rsid = null, string? gene = null, string? name = null, string? group = null, string? watchAllele = null, List<Guid>? markerIds = null,
        string? about = null, string? means = null, string? todo = null, CancellationToken ct = default)
    {
        var household = await AssistantRequest.HouseholdAsync(accessor);
        var v = (await library.GetAsync(household, ct)).Variants.SingleOrDefault(x => x.Id == variantId) ?? throw AssistantRequest.NotFound("Variant");
        var request = AssistantRequest.Validated(new GeneticVariantRequest(rsid ?? v.Rsid, gene ?? v.Gene, name ?? v.Name, group ?? v.Group,
            watchAllele ?? v.WatchAllele, markerIds ?? v.MarkerIds, about ?? v.About, means ?? v.Means, todo ?? v.Todo));
        return (await library.UpdateAsync(household, variantId, request, ct)).OrNotFound("Variant");
    }

    [McpServerTool(Name = "unfollow_genetic_variant", Destructive = true, Title = "Ne plus suivre un variant")]
    [Description("Retire un variant de la liste suivie ; le fichier de génotype ne change pas.")]
    public static async Task<string> UnfollowGeneticVariant(IHttpContextAccessor accessor, GenotypeLibrary library, Guid variantId, CancellationToken ct = default) =>
        await library.RemoveAsync(await AssistantRequest.HouseholdAsync(accessor), variantId, ct) ? "Variant retiré." : throw AssistantRequest.NotFound("Variant");
}
