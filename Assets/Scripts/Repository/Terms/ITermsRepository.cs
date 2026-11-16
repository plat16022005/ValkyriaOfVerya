using System;
using System.Collections.Generic;

/// <summary>
/// [Repository Interface] Định nghĩa các thao tác đọc Điều khoản (Terms) và Chính sách (Policy) từ Firestore GameConfig.
/// </summary>
public interface ITermsRepository
{
    /// <summary>
    /// Tải danh sách Điều khoản Dịch vụ từ document GameConfig/Terms.
    /// </summary>
    void GetTermsList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure);

    /// <summary>
    /// Tải danh sách Chính sách Bảo mật từ document GameConfig/Policy.
    /// </summary>
    void GetPolicyList(Action<List<GameTermItem>> onSuccess, Action<string> onFailure);
}
