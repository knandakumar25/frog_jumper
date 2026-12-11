using System.Runtime.CompilerServices;

// The test assemblies use isolated HTTP and credential storage in place of the Windows account.
// The optional Epic assembly implements the platform interface.
[assembly: InternalsVisibleTo("AxiomForce.Eos")]
[assembly: InternalsVisibleTo("AxiomForce.Tests.EditMode")]
[assembly: InternalsVisibleTo("AxiomForce.Tests.PlayMode")]
