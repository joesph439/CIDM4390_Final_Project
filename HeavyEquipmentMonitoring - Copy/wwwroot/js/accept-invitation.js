document.addEventListener("DOMContentLoaded", function () {

    const passwordInput = document.getElementById("Input_Password");

    const confirmPasswordInput = document.getElementById("Input_ConfirmPassword");

    const matchMessage = document.getElementById("passwordMatchMessage");

    // Invalid invitations do not contain password fields.

    if (!passwordInput || !confirmPasswordInput) {
        return;
    }

    // PASSWORD REQUIREMENT INDICATORS

    function updateRequirement(elementId, isMet) {

        const requirement = document.getElementById(elementId);

        if (!requirement) {
            return;
        }

        const icon = requirement.querySelector(".requirement-icon");

        requirement.classList.toggle("is-met", isMet);

        if (icon) {
            icon.textContent = isMet ? "✓" : "○";
        }

    }

    function validatePassword() {

        const password = passwordInput.value;

        updateRequirement("requirementLength", password.length >= 6);

        updateRequirement("requirementUppercase", /[A-Z]/.test(password));

        updateRequirement("requirementLowercase", /[a-z]/.test(password));

        updateRequirement("requirementNumber", /[0-9]/.test(password));

        updateRequirement("requirementSpecial", /[^a-zA-Z0-9]/.test(password));

        validatePasswordMatch();

    }

    // PASSWORD CONFIRMATION

    function validatePasswordMatch() {

        if (!matchMessage) {
            return;
        }

        const password = passwordInput.value;

        const confirmation = confirmPasswordInput.value;

        matchMessage.classList.remove("is-match", "is-mismatch");

        if (confirmation.length === 0) {

            matchMessage.textContent = "";

            return;

        }

        if (password === confirmation) {

            matchMessage.textContent = "Passwords match.";

            matchMessage.classList.add("is-match");

        } else {

            matchMessage.textContent = "Passwords do not match.";

            matchMessage.classList.add("is-mismatch");

        }

    }

    // PASSWORD VISIBILITY

    const toggleButtons = document.querySelectorAll(".invitation-password-toggle");

    toggleButtons.forEach(function (button) {

        button.addEventListener("click", function () {

            const targetId = button.dataset.passwordTarget;

            const target = document.getElementById(targetId);

            if (!target) {
                return;
            }

            const isHidden = target.type === "password";

            target.type = isHidden ? "text" : "password";

            button.textContent = isHidden ? "Hide" : "Show";

            button.setAttribute("aria-pressed", String(isHidden));

            const fieldName = targetId === "Input_ConfirmPassword" ? "password confirmation" : "password";

            button.setAttribute("aria-label", (isHidden ? "Hide " : "Show ") + fieldName);

        });

    });

    // EVENT LISTENERS

    passwordInput.addEventListener("input", validatePassword);

    confirmPasswordInput.addEventListener("input", validatePasswordMatch);

    // INITIAL STATE

    validatePassword();

});
