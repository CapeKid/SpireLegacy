// Lists member references from the mod DLL into game types whose exact compiled signature is absent
// from another branch's sts2.dll (calls that would throw MissingMethodException there).
// usage: branchcheck <mod.dll> <target sts2.dll> | branchcheck --dump <sts2.dll> <TypeOrMember>...
using System.Collections.Immutable;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
if (args[0] == "--dump") { var d = N.Open(args[1]);
  foreach (var th in d.TypeDefinitions) { var t = d.GetTypeDefinition(th); var tn = N.Full(d, th); if (!args.Skip(2).Any(a => tn.EndsWith("." + a))) continue;
    foreach (var mh in t.GetMethods()) { var m = d.GetMethodDefinition(mh); var nm = d.GetString(m.Name); if (args.Skip(2).Any(a => a == nm) || nm == ".ctor") Console.WriteLine(tn + "::" + nm + N.Sig(m.DecodeSignature(new P(d), null)) + " params=" + string.Join(",", m.GetParameters().Select(ph => { var pp = d.GetParameter(ph); return d.GetString(pp.Name) + ((pp.Attributes & System.Reflection.ParameterAttributes.HasDefault) != 0 ? "=opt" : ""); }))); } }
  return 0; }
var mod = N.Open(args[0]); var tgt = N.Open(args[1]);
var defs = new HashSet<string>();
foreach (var th in tgt.TypeDefinitions) { var t = tgt.GetTypeDefinition(th); var tn = N.Full(tgt, th);
  foreach (var mh in t.GetMethods()) { var m = tgt.GetMethodDefinition(mh); defs.Add(tn + "::" + tgt.GetString(m.Name) + N.Sig(m.DecodeSignature(new P(tgt), null))); }
  foreach (var fh in t.GetFields()) { var f = tgt.GetFieldDefinition(fh); defs.Add(tn + "::" + tgt.GetString(f.Name) + " " + f.DecodeSignature(new P(tgt), null)); } }
var missing = 0;
var tgtTypes = new HashSet<string>(tgt.TypeDefinitions.Select(h => N.Full(tgt, h)));
foreach (var h in mod.MemberReferences) { var m = mod.GetMemberReference(h); string tn;
  if (m.Parent.Kind == HandleKind.TypeReference) tn = N.RefName(mod, (TypeReferenceHandle)m.Parent);
  else if (m.Parent.Kind == HandleKind.TypeSpecification) { var s = mod.GetTypeSpecification((TypeSpecificationHandle)m.Parent).DecodeSignature(new P(mod), null); tn = s.Split('<')[0]; }
  else continue;
  if (!tgtTypes.Contains(tn)) continue;
  string key = m.GetKind() == MemberReferenceKind.Method ? tn + "::" + mod.GetString(m.Name) + N.Sig(m.DecodeMethodSignature(new P(mod), null)) : tn + "::" + mod.GetString(m.Name) + " " + m.DecodeFieldSignature(new P(mod), null);
  if (!defs.Contains(key)) { missing++; Console.WriteLine("MISSING " + key); } }
return missing == 0 ? 0 : 1;
static class N {
public static MetadataReader Open(string p) => new PEReader(File.OpenRead(p)).GetMetadataReader();
public static string Sig(MethodSignature<string> s) => "(" + string.Join(",", s.ParameterTypes) + ")" + s.ReturnType + (s.GenericParameterCount > 0 ? "`" + s.GenericParameterCount : "");
public static string Full(MetadataReader r, TypeDefinitionHandle h) { var t = r.GetTypeDefinition(h); var n = r.GetString(t.Name); var d = t.GetDeclaringType(); return d.IsNil ? r.GetString(t.Namespace) + "." + n : Full(r, d) + "/" + n; }
public static string RefName(MetadataReader r, TypeReferenceHandle h) { var t = r.GetTypeReference(h); var n = r.GetString(t.Name); return t.ResolutionScope.Kind == HandleKind.TypeReference ? RefName(r, (TypeReferenceHandle)t.ResolutionScope) + "/" + n : r.GetString(t.Namespace) + "." + n; }
}
class P(MetadataReader _) : ISignatureTypeProvider<string, object> {
  public string GetArrayType(string e, ArrayShape s) => e + "[" + s.Rank + "]"; public string GetByReferenceType(string e) => e + "&";
  public string GetFunctionPointerType(MethodSignature<string> s) => "fnptr"; public string GetGenericInstantiation(string g, ImmutableArray<string> a) => g + "<" + string.Join(",", a) + ">";
  public string GetGenericMethodParameter(object c, int i) => "!!" + i; public string GetGenericTypeParameter(object c, int i) => "!" + i;
  public string GetModifiedType(string m, string u, bool req) => u; public string GetPinnedType(string e) => e; public string GetPointerType(string e) => e + "*";
  public string GetPrimitiveType(PrimitiveTypeCode t) => t.ToString(); public string GetSZArrayType(string e) => e + "[]";
  public string GetTypeFromDefinition(MetadataReader rr, TypeDefinitionHandle h, byte k) => N.Full(rr, h);
  public string GetTypeFromReference(MetadataReader rr, TypeReferenceHandle h, byte k) => N.RefName(rr, h);
  public string GetTypeFromSpecification(MetadataReader rr, object c, TypeSpecificationHandle h, byte k) => rr.GetTypeSpecification(h).DecodeSignature(this, c); }
