using System.Runtime.CompilerServices;

// The test assemblies use isolated HTTP and credential storage in place of the Windows account.
[assembly: InternalsVisibleTo("AxiomForce.Tests.EditMode")]
[assembly: InternalsVisibleTo("AxiomForce.Tests.PlayMode")]
