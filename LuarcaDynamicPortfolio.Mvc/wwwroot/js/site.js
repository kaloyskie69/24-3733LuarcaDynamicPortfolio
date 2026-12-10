// Prevent double form submission across POST forms and enhance Admin UX.
(function () {
    'use strict';

    document.addEventListener('DOMContentLoaded', function () {
        // 1. Double-submit prevention for POST forms
        document.querySelectorAll('form[method="post"]').forEach(function (form) {
            form.addEventListener('submit', function (e) {
                // Respect client-side jQuery validation if active on the form
                if (window.jQuery && typeof window.jQuery(form).valid === 'function') {
                    if (!window.jQuery(form).valid()) {
                        return;
                    }
                }

                if (form.dataset.submitting === 'true') {
                    e.preventDefault();
                    return;
                }

                form.dataset.submitting = 'true';
                var submitBtns = form.querySelectorAll('button[type="submit"], input[type="submit"]');
                submitBtns.forEach(function (btn) {
                    btn.disabled = true;
                });

                // Safety reset in case submission stalls or user returns via browser back
                setTimeout(function () {
                    form.dataset.submitting = 'false';
                    submitBtns.forEach(function (btn) {
                        btn.disabled = false;
                    });
                }, 8000);
            });
        });

        window.addEventListener('pageshow', function () {
            document.querySelectorAll('form[method="post"]').forEach(function (form) {
                form.dataset.submitting = 'false';
                form.querySelectorAll('button[type="submit"], input[type="submit"]').forEach(function (btn) {
                    btn.disabled = false;
                });
            });
        });

        // 2. Sync Admin tab and content accordion state into URL query string
        var accordionMap = {
            '#collapseCompany': 'content-company',
            '#collapseProducts': 'content-products',
            '#collapseContact': 'content-contact',
            '#collapseOwner': 'content-owner'
        };

        function updateActiveTabParam(tabName) {
            if (tabName && window.history && window.history.replaceState) {
                var url = new URL(window.location.href);
                url.searchParams.set('activeTab', tabName);
                window.history.replaceState({}, '', url.toString());
            }
        }

        document.querySelectorAll('#adminTabs button[data-bs-toggle="pill"]').forEach(function (btn) {
            btn.addEventListener('shown.bs.tab', function (event) {
                var target = event.target.getAttribute('data-bs-target');
                if (target === '#tab-users') updateActiveTabParam('users');
                else if (target === '#tab-stats') updateActiveTabParam('stats');
                else if (target === '#tab-content') {
                    var openAccordion = document.querySelector('#contentAccordion .accordion-collapse.show');
                    var mapped = openAccordion ? accordionMap['#' + openAccordion.id] : 'content-company';
                    updateActiveTabParam(mapped || 'content-company');
                }
            });
        });

        document.querySelectorAll('#contentAccordion .accordion-collapse').forEach(function (collapseEl) {
            collapseEl.addEventListener('shown.bs.collapse', function () {
                updateActiveTabParam(accordionMap['#' + collapseEl.id]);
            });
        });
    });

    // Expose Product/Service edit helpers globally for Admin table actions
    window.editProductService = function (btn) {
        var idInput = document.getElementById('psId');
        var titleInput = document.getElementById('psTitle');
        var categorySelect = document.getElementById('psCategory');
        var tagsInput = document.getElementById('psTags');
        var descInput = document.getElementById('psDescription');
        var urlInput = document.getElementById('psActionUrl');
        var orderInput = document.getElementById('psDisplayOrder');
        var activeInput = document.getElementById('psIsActive');
        var formTitle = document.getElementById('psFormTitle');
        var submitBtn = document.getElementById('psSubmitBtn');
        var cancelBtn = document.getElementById('psCancelBtn');
        var formBox = document.getElementById('psFormBox');

        if (!idInput || !titleInput) return;

        idInput.value = btn.getAttribute('data-id') || '0';
        titleInput.value = btn.getAttribute('data-title') || '';
        categorySelect.value = btn.getAttribute('data-category') || 'Service';
        tagsInput.value = btn.getAttribute('data-tags') || '';
        descInput.value = btn.getAttribute('data-description') || '';
        urlInput.value = btn.getAttribute('data-actionurl') || '';
        orderInput.value = btn.getAttribute('data-order') || '1';
        activeInput.value = btn.getAttribute('data-active') || 'true';

        formTitle.textContent = 'EDIT PRODUCT OR SERVICE #' + idInput.value;
        submitBtn.textContent = 'Save Changes';
        cancelBtn.classList.remove('d-none');

        if (formBox && formBox.scrollIntoView) {
            formBox.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }
        titleInput.focus();
    };

    window.resetProductServiceForm = function () {
        var form = document.getElementById('psForm');
        if (form) form.reset();

        document.getElementById('psId').value = '0';
        document.getElementById('psIsActive').value = 'true';
        document.getElementById('psDisplayOrder').value = '1';
        document.getElementById('psFormTitle').textContent = 'ADD PRODUCT OR SERVICE';
        document.getElementById('psSubmitBtn').textContent = 'Add Item';
        document.getElementById('psCancelBtn').classList.add('d-none');
    };
})();
