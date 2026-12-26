using MessagePack.Formatters;

namespace Polhem.Api.Core.MessagePack
{
    internal static partial class WireContracts
    {
        /// <summary>
        /// Registers the form API wire contracts.
        /// </summary>
        private static void AddFormMessages(List<IMessagePackFormatter> list)
        {
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.ResetUserPasswordRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.ResetUserPasswordRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.ResetUserPasswordRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.ResetUserPasswordRequest.NewPassword), static x => x.NewPassword, static (x, v) => x.NewPassword = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.ResetUserPasswordResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.ResetUserPasswordResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetCompanyAccessRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetCompanyAccessRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetCompanyAccessRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetCompanyAccessResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetCompanyAccessResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetCompanyAccessResponse.Companies), static x => x.Companies, static (x, v) => x.Companies = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetCompanyAccessRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetCompanyAccessRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetCompanyAccessRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetCompanyAccessRequest.AddedCompanyIds), static x => x.AddedCompanyIds, static (x, v) => x.AddedCompanyIds = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetCompanyAccessRequest.RemovedCompanyIds), static x => x.RemovedCompanyIds, static (x, v) => x.RemovedCompanyIds = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetCompanyAccessResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetCompanyAccessResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetGroupAccountsRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetGroupAccountsRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetGroupAccountsResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetGroupAccountsResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetGroupAccountsResponse.Accounts), static x => x.Accounts, static (x, v) => x.Accounts = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledRequest.Enabled), static x => x.Enabled, static (x, v) => x.Enabled = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetGroupAccountEnabledResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.DeleteRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.DeleteResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteResponse.RowsAffected), static x => x.RowsAffected, static (x, v) => x.RowsAffected = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.DeleteUserQueryRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteUserQueryRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteUserQueryRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.DeleteUserQueryResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteUserQueryResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.DeleteUserQueryResponse.RowsAffected), static x => x.RowsAffected, static (x, v) => x.RowsAffected = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.FieldValueChangeRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeRequest.TableName), static x => x.TableName, static (x, v) => x.TableName = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeRequest.FieldName), static x => x.FieldName, static (x, v) => x.FieldName = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeRequest.Value), static x => x.Value, static (x, v) => x.Value = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeRequest.Row), static x => x.Row, static (x, v) => x.Row = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.FieldValueChangeResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeResponse.Values), static x => x.Values, static (x, v) => x.Values = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeResponse.Errors), static x => x.Errors, static (x, v) => x.Errors = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.FieldValueChangeResponse.Warnings), static x => x.Warnings, static (x, v) => x.Warnings = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetDataRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetDataRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetDataRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetDataResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetDataResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetDataResponse.DataSet), static x => x.DataSet, static (x, v) => x.DataSet = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetListRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListRequest.SelectFields), static x => x.SelectFields, static (x, v) => x.SelectFields = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListRequest.Filter), static x => x.Filter, static (x, v) => x.Filter = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListRequest.SortFields), static x => x.SortFields, static (x, v) => x.SortFields = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListRequest.Paging), static x => x.Paging, static (x, v) => x.Paging = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetListResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListResponse.Table), static x => x.Table, static (x, v) => x.Table = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetListResponse.Paging), static x => x.Paging, static (x, v) => x.Paging = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetLookupRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupRequest.SearchText), static x => x.SearchText, static (x, v) => x.SearchText = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupRequest.Paging), static x => x.Paging, static (x, v) => x.Paging = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetLookupResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupResponse.Table), static x => x.Table, static (x, v) => x.Table = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetLookupResponse.Paging), static x => x.Paging, static (x, v) => x.Paging = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetNewDataRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetNewDataRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetNewDataResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetNewDataResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetNewDataResponse.DataSet), static x => x.DataSet, static (x, v) => x.DataSet = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetUserQueriesRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetUserQueriesRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.GetUserQueriesResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetUserQueriesResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetUserQueriesResponse.Table), static x => x.Table, static (x, v) => x.Table = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.GetUserQueriesResponse.DefaultRowId), static x => x.DefaultRowId, static (x, v) => x.DefaultRowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SaveRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveRequest.DataSet), static x => x.DataSet, static (x, v) => x.DataSet = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SaveResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveResponse.DataSet), static x => x.DataSet, static (x, v) => x.DataSet = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveResponse.AffectedRows), static x => x.AffectedRows, static (x, v) => x.AffectedRows = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SaveUserQueryRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryRequest.Name), static x => x.Name, static (x, v) => x.Name = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryRequest.IsShared), static x => x.IsShared, static (x, v) => x.IsShared = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryRequest.Criteria), static x => x.Criteria, static (x, v) => x.Criteria = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SaveUserQueryResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SaveUserQueryResponse.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetDefaultUserQueryRequest>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetDefaultUserQueryRequest.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetDefaultUserQueryRequest.RowId), static x => x.RowId, static (x, v) => x.RowId = v)
                .Build());
            list.Add(WireContract.For<Polhem.Api.Core.Messages.Form.SetDefaultUserQueryResponse>()
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetDefaultUserQueryResponse.Parameters), static x => x.Parameters, static (x, v) => x.Parameters = v)
                .Member(nameof(Polhem.Api.Core.Messages.Form.SetDefaultUserQueryResponse.DefaultRowId), static x => x.DefaultRowId, static (x, v) => x.DefaultRowId = v)
                .Build());
        }
    }
}
