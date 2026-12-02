using UnityEngine;

namespace BagSystem.Shop
{

    //完成总配置
    public sealed class ShopBootstrap : MonoBehaviour
    {
        [SerializeField] private ShopCatalog catalog;   //模型层
        [SerializeField] private ShopView view;     //视图层
        private ShopPresenter presenter;    //控制层

        //初始化mvc
        private void Start()
        {
            if (catalog == null || view == null) throw new System.InvalidOperationException("ShopBootstrap缺少Catalog或View引用。");
            presenter = new ShopPresenter(catalog, view); 
            presenter.Initialize();
        }

        //清空事件
        private void OnDestroy() 
        {
            if (presenter != null) presenter.Dispose(); 
        }
    }
}
