namespace Apex.Application.Admin;

public interface IFixIdentityProvider
{
    (string SenderCompId, string TargetCompId) GetCurrentIdentity();
}
