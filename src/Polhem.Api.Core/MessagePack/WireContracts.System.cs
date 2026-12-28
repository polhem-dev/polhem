using MessagePack.Formatters;

namespace Polhem.Api.Core.MessagePack
{
    internal static partial class WireContracts
    {
        /// <summary>
        /// Registers the system API wire contracts.
        /// </summary>
        private static void AddSystemMessages(List<IMessagePackFormatter> list)
        {
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ChangePasswordRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangePasswordRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangePasswordRequest.CurrentPassword), static x => x.CurrentPassword, static (x, v) => x.CurrentPassword = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangePasswordRequest.NewPassword), static x => x.NewPassword, static (x, v) => x.NewPassword = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ChangePasswordResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangePasswordResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.CreateApiKeyRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.SysName), static x => x.SysName, static (x, v) => x.SysName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.KeyType), static x => x.KeyType, static (x, v) => x.KeyType = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.Contact), static x => x.Contact, static (x, v) => x.Contact = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyRequest.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.CreateApiKeyResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyResponse.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateApiKeyResponse.ApiKey), static x => x.ApiKey, static (x, v) => x.ApiKey = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.CreateSessionRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionRequest.UserId), static x => x.UserId, static (x, v) => x.UserId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionRequest.ExpiresIn), static x => x.ExpiresIn, static (x, v) => x.ExpiresIn = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.CreateSessionResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionResponse.AccessToken), static x => x.AccessToken, static (x, v) => x.AccessToken = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.CreateSessionResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetCommonConfigurationRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCommonConfigurationRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetCommonConfigurationResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCommonConfigurationResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCommonConfigurationResponse.CommonConfiguration), static x => x.CommonConfiguration, static (x, v) => x.CommonConfiguration = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsRequest.CustomizeId), static x => x.CustomizeId, static (x, v) => x.CustomizeId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetCustomizePluginSettingsResponse.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetDefineRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDefineRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDefineRequest.DefineType), static x => x.DefineType, static (x, v) => x.DefineType = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDefineRequest.Keys), static x => x.Keys, static (x, v) => x.Keys = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetDefineResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDefineResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDefineResponse.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetDepartmentTreeRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDepartmentTreeRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetDepartmentTreeResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDepartmentTreeResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetDepartmentTreeResponse.Tree), static x => x.Tree, static (x, v) => x.Tree = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetFormLayoutRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormLayoutRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormLayoutRequest.ProgId), static x => x.ProgId, static (x, v) => x.ProgId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormLayoutRequest.LayoutId), static x => x.LayoutId, static (x, v) => x.LayoutId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetFormLayoutResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormLayoutResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormLayoutResponse.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetFormSchemaRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormSchemaRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormSchemaRequest.ProgId), static x => x.ProgId, static (x, v) => x.ProgId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetFormSchemaResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormSchemaResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetFormSchemaResponse.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetLanguageRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetLanguageRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetLanguageRequest.Lang), static x => x.Lang, static (x, v) => x.Lang = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetLanguageRequest.Namespace), static x => x.Namespace, static (x, v) => x.Namespace = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.GetLanguageResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.GetLanguageResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.GetLanguageResponse.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListApiKeysRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListApiKeysRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListApiKeysResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListApiKeysResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListApiKeysResponse.ApiKeys), static x => x.ApiKeys, static (x, v) => x.ApiKeys = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LoginRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginRequest.UserId), static x => x.UserId, static (x, v) => x.UserId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginRequest.Password), static x => x.Password, static (x, v) => x.Password = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginRequest.ClientPublicKey), static x => x.ClientPublicKey, static (x, v) => x.ClientPublicKey = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LoginResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.AccessToken), static x => x.AccessToken, static (x, v) => x.AccessToken = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.ApiEncryptionKey), static x => x.ApiEncryptionKey, static (x, v) => x.ApiEncryptionKey = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.UserId), static x => x.UserId, static (x, v) => x.UserId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.UserName), static x => x.UserName, static (x, v) => x.UserName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.TimeZone), static x => x.TimeZone, static (x, v) => x.TimeZone = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.Culture), static x => x.Culture, static (x, v) => x.Culture = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.Company), static x => x.Company, static (x, v) => x.Company = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.Capabilities), static x => x.Capabilities, static (x, v) => x.Capabilities = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.ProgramCapabilities), static x => x.ProgramCapabilities, static (x, v) => x.ProgramCapabilities = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.UserRowId), static x => x.UserRowId, static (x, v) => x.UserRowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.LoginResponse.EmployeeRowId), static x => x.EmployeeRowId, static (x, v) => x.EmployeeRowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LogoutRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LogoutRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.LogoutResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.LogoutResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.OperatorLoginRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginRequest.Password), static x => x.Password, static (x, v) => x.Password = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginRequest.ClientPublicKey), static x => x.ClientPublicKey, static (x, v) => x.ClientPublicKey = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.OperatorLoginResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.AccessToken), static x => x.AccessToken, static (x, v) => x.AccessToken = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.ApiEncryptionKey), static x => x.ApiEncryptionKey, static (x, v) => x.ApiEncryptionKey = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.OperatorName), static x => x.OperatorName, static (x, v) => x.OperatorName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.TimeZone), static x => x.TimeZone, static (x, v) => x.TimeZone = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.OperatorLoginResponse.Culture), static x => x.Culture, static (x, v) => x.Culture = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ChangeOperatorPasswordRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangeOperatorPasswordRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangeOperatorPasswordRequest.CurrentPassword), static x => x.CurrentPassword, static (x, v) => x.CurrentPassword = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangeOperatorPasswordRequest.NewPassword), static x => x.NewPassword, static (x, v) => x.NewPassword = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ChangeOperatorPasswordResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ChangeOperatorPasswordResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddOperatorRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddOperatorRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddOperatorRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddOperatorRequest.OperatorName), static x => x.OperatorName, static (x, v) => x.OperatorName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddOperatorRequest.Password), static x => x.Password, static (x, v) => x.Password = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddOperatorResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddOperatorResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.DisableOperatorRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.DisableOperatorRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.DisableOperatorRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.DisableOperatorResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.DisableOperatorResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ResetOperatorPasswordRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ResetOperatorPasswordRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ResetOperatorPasswordRequest.OperatorId), static x => x.OperatorId, static (x, v) => x.OperatorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ResetOperatorPasswordRequest.Password), static x => x.Password, static (x, v) => x.Password = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ResetOperatorPasswordResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ResetOperatorPasswordResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.PingRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.PingRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingRequest.ClientName), static x => x.ClientName, static (x, v) => x.ClientName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingRequest.TraceId), static x => x.TraceId, static (x, v) => x.TraceId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.PingResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.Status), static x => x.Status, static (x, v) => x.Status = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.ServerTime), static x => x.ServerTime, static (x, v) => x.ServerTime = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.ApiKeyStatus), static x => x.ApiKeyStatus, static (x, v) => x.ApiKeyStatus = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.Version), static x => x.Version, static (x, v) => x.Version = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.PingResponse.TraceId), static x => x.TraceId, static (x, v) => x.TraceId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsRequest.CustomizeId), static x => x.CustomizeId, static (x, v) => x.CustomizeId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsRequest.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveCustomizePluginSettingsResponse.PluginCount), static x => x.PluginCount, static (x, v) => x.PluginCount = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveDefineRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveDefineRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveDefineRequest.DefineType), static x => x.DefineType, static (x, v) => x.DefineType = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveDefineRequest.Xml), static x => x.Xml, static (x, v) => x.Xml = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveDefineRequest.Keys), static x => x.Keys, static (x, v) => x.Keys = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SaveDefineResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SaveDefineResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListCompaniesRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListCompaniesRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListCompaniesResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListCompaniesResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListCompaniesResponse.Companies), static x => x.Companies, static (x, v) => x.Companies = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListCompaniesResponse.IsMultiTenant), static x => x.IsMultiTenant, static (x, v) => x.IsMultiTenant = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListCompaniesResponse.AvailableDatabaseIds), static x => x.AvailableDatabaseIds, static (x, v) => x.AvailableDatabaseIds = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddCompanyRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.CompanyName), static x => x.CompanyName, static (x, v) => x.CompanyName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.CompanyDatabaseId), static x => x.CompanyDatabaseId, static (x, v) => x.CompanyDatabaseId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.AdministratorId), static x => x.AdministratorId, static (x, v) => x.AdministratorId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.AdministratorName), static x => x.AdministratorName, static (x, v) => x.AdministratorName = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyRequest.AdministratorPassword), static x => x.AdministratorPassword, static (x, v) => x.AdministratorPassword = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddCompanyResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddCompanyResponse.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.RenameCompanyRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameCompanyRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameCompanyRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameCompanyRequest.CompanyName), static x => x.CompanyName, static (x, v) => x.CompanyName = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.RenameCompanyResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameCompanyResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetCompanyEnabledRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyEnabledRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyEnabledRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyEnabledRequest.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetCompanyEnabledResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyEnabledResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListTenantsRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListTenantsRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.ListTenantsResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.ListTenantsResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListTenantsResponse.Tenants), static x => x.Tenants, static (x, v) => x.Tenants = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.ListTenantsResponse.IsMultiTenant), static x => x.IsMultiTenant, static (x, v) => x.IsMultiTenant = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddTenantRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddTenantRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddTenantRequest.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddTenantRequest.TenantName), static x => x.TenantName, static (x, v) => x.TenantName = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.AddTenantResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.AddTenantResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.AddTenantResponse.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.RenameTenantRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameTenantRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameTenantRequest.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameTenantRequest.TenantName), static x => x.TenantName, static (x, v) => x.TenantName = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.RenameTenantResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.RenameTenantResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetTenantHeadCompanyRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetTenantHeadCompanyRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetTenantHeadCompanyRequest.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetTenantHeadCompanyRequest.HeadCompanyId), static x => x.HeadCompanyId, static (x, v) => x.HeadCompanyId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetTenantHeadCompanyResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetTenantHeadCompanyResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetCompanyTenantRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyTenantRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyTenantRequest.CompanyId), static x => x.CompanyId, static (x, v) => x.CompanyId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyTenantRequest.TenantId), static x => x.TenantId, static (x, v) => x.TenantId = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetCompanyTenantResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetCompanyTenantResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());

            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetApiKeyEnabledRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledRequest.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledRequest.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetApiKeyEnabledResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledResponse.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyEnabledResponse.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetApiKeyExpiryRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryRequest.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryRequest.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.System.SetApiKeyExpiryResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryResponse.SysId), static x => x.SysId, static (x, v) => x.SysId = v)
                .Member(nameof(Polhem.Api.Core.Messages.System.SetApiKeyExpiryResponse.ExpiredAt), static x => x.ExpiredAt, static (x, v) => x.ExpiredAt = v)
                .Build());
        }
    }
}
